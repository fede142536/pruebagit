using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Materiales planos sin iluminación (baratos para móviles de gama baja). Se parte de un material guardado en
    /// <c>Resources</c> —lo crea el script del editor— para que su shader entre en la compilación del juego.
    /// </summary>
    public static class Materials
    {
        private const string TemplateName = "FootballUnlit";
        private static Material _template;
        private static readonly Dictionary<int, Material> Cache = new Dictionary<int, Material>();

        /// <summary>Devuelve un material del color dado (se reutiliza entre llamadas).</summary>
        /// <param name="color">Color.</param>
        public static Material Get(Color color)
        {
            Color32 c = color;
            int key = c.r | (c.g << 8) | (c.b << 16) | (c.a << 24);
            if (Cache.TryGetValue(key, out Material cached))
            {
                return cached;
            }

            var material = new Material(Template());
            material.color = color;
            // Se dibujan ambas caras (las mallas generadas por código no dependen del orden de sus vértices).
            // No se activa el dibujo por instancias: exige variantes de shader que algunas tarjetas manejan mal
            // (posible causa de la pantalla rosa en el PC del usuario); el agrupado SRP de URP ya reduce el coste.
            material.SetFloat("_Cull", 0f);
            Cache[key] = material;
            return material;
        }

        private static readonly Dictionary<int, Material> TexturedCache = new Dictionary<int, Material>();

        /// <summary>
        /// Material sin iluminación con una textura (el césped). El color multiplica la textura (así el clima la oscurece). Si el shader base no admite
        /// textura, devuelve null y quien llama usa un color liso.
        /// </summary>
        /// <param name="texture">Textura.</param>
        /// <param name="tint">Color que multiplica la textura (blanco: tal cual).</param>
        public static Material GetTextured(Texture2D texture, Color tint)
        {
            Color32 c = tint;
            // GetHashCode de un objeto de Unity es su identificador; GetInstanceID() está obsoleto en Unity 6.6.
            int key = (c.r | (c.g << 8) | (c.b << 16) | (c.a << 24)) ^ (texture != null ? texture.GetHashCode() * 31 : 0);
            if (TexturedCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Material material = CreateTextured(texture, tint);
            if (material != null)
            {
                TexturedCache[key] = material;
            }

            return material;
        }

        /// <summary>Lo mismo que <see cref="GetTextured"/>, pero un material nuevo que libera quien lo pide (para una textura que dura poco).</summary>
        /// <param name="texture">Textura.</param>
        /// <param name="tint">Color que multiplica la textura.</param>
        /// <returns>El material, o null si el shader base no admite textura.</returns>
        public static Material CreateTextured(Texture2D texture, Color tint)
        {
            var material = new Material(Template());
            material.color = tint;
            if (texture != null && material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", texture);
            }
            else if (texture != null && material.HasProperty("_MainTex"))
            {
                material.mainTexture = texture;
            }
            else
            {
                Object.Destroy(material); // el shader de reserva no admite textura: quien llama usa el verde liso (si no, la cancha saldría blanca)
                return null;
            }

            material.SetFloat("_Cull", 0f);
            return material;
        }

        private static Material _glow;

        /// <summary>
        /// Material del resplandor de los reflectores: mezcla con transparencia (shader de sprites, siempre incluido en la compilación). El color de la malla
        /// fija la intensidad. Devuelve null si el dispositivo no lo admite; entonces el estadio queda sin resplandor.
        /// </summary>
        public static Material GetGlow()
        {
            if (_glow != null)
            {
                return _glow;
            }

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null || !shader.isSupported)
            {
                return null;
            }

            _glow = new Material(shader);
            _glow.mainTexture = GlowTexture.Get();
            return _glow;
        }

        private static Material _shade;

        /// <summary>Material del oscurecido bajo los pies (<see cref="FootShade"/>): una mancha suave con transparencia. Devuelve null si el dispositivo no lo admite.</summary>
        public static Material GetShade()
        {
            if (_shade == null && GetGlow() != null)
            {
                _shade = new Material(_glow);
                _shade.mainTexture = GlowTexture.GetShade();
                _shade.color = new Color(0.01f, 0.04f, 0.015f, ViewTuning.Current.Shade.Strength);
            }

            return _shade;
        }

        private static Material _ballShade;

        /// <summary>Sombra de contacto compartida de la pelota.</summary>
        internal static Material GetBallShade() =>
            _ballShade != null ? _ballShade : (_ballShade = CreateStain(new Color(0.01f, 0.035f, 0.02f), 0.55f));

        /// <summary>Mancha suave sobre el césped (la tierra de una cancha gastada). Devuelve null si el dispositivo no la admite.</summary>
        /// <param name="color">Color.</param>
        /// <param name="alpha">Opacidad.</param>
        public static Material CreateStain(Color color, float alpha)
        {
            if (GetGlow() == null)
            {
                return null;
            }

            return new Material(_glow) { mainTexture = GlowTexture.GetShade(), color = new Color(color.r, color.g, color.b, alpha), renderQueue = StainQueue };
        }

        /// <summary>Material de lo que se ve detrás del estadio: color por vértice, sin profundidad y dibujado antes que todo. Devuelve null si el dispositivo no lo admite.</summary>
        public static Material CreateScenery()
        {
            if (GetGlow() == null)
            {
                return null;
            }

            if (_white == null)
            {
                _white = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                _white.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) });
                _white.Apply();
            }

            return new Material(_glow) { mainTexture = _white, color = Color.white, renderQueue = SceneryQueue };
        }

        private static Texture2D _white;
        private const int SceneryQueue = 1000; // el fondo de Unity: primero el cielo y la ciudad, después todo lo demás encima
        private const int StainQueue = 2050; // después del césped y antes de las sombras de los jugadores
        private const string PlayerShaderName = "FootballPlayer";
        private const string CrowdShaderName = "FootballCrowd";
        private const string ShadowPassName = "SRPDefaultUnlit";
        /// <summary>
        /// Cola de dibujo de los jugadores: después de la cancha y del estadio (2000), así la sombra proyectada, que no escribe
        /// profundidad, no queda tapada por el césped que se dibuje más tarde.
        /// </summary>
        public const int PlayerRenderQueue = 2100;
        private static readonly Dictionary<int, Material> CrowdCache = new Dictionary<int, Material>();
        private static readonly int CrowdBounceId = Shader.PropertyToID("_CrowdBounce");
        private static readonly int LightGainId = Shader.PropertyToID("_LightGain");

        /// <summary>Verdadero si el shader del público (con el rebote en la GPU) funciona en este dispositivo; si no, el público usa el material de los jugadores y se mueve solo por tramos.</summary>
        public static bool CrowdShaderAvailable
        {
            get
            {
                if (!_crowdShaderChecked)
                {
                    _crowdShaderChecked = true;
                    Shader crowd = Resources.Load<Shader>(CrowdShaderName);
                    _crowdShader = crowd != null && crowd.isSupported ? crowd : null;
                }

                return _crowdShader != null;
            }
        }
        private static readonly int AmbientId = Shader.PropertyToID("_Ambient");
        /// <summary>Ganancia de la luz del público de día (el valor por defecto del shader).</summary>
        public const float DefaultCrowdGain = 0.95f;
        /// <summary>Luz ambiente del público de día (el valor por defecto del shader).</summary>
        public const float DefaultCrowdAmbient = 0.3f;
        private static float _crowdGain = DefaultCrowdGain, _crowdAmbient = DefaultCrowdAmbient;

        /// <summary>
        /// Ajusta cuánta luz recibe el público (de noche, menos que los jugadores). Vale para los materiales ya creados y para los nuevos; cada partido
        /// la fija al armar su estadio, así un partido de noche no deja oscuro el siguiente.
        /// </summary>
        /// <param name="gain">Ganancia de la luz principal.</param>
        /// <param name="ambient">Luz ambiente.</param>
        public static void SetCrowdLight(float gain, float ambient)
        {
            _crowdGain = gain;
            _crowdAmbient = ambient;
            foreach (Material material in CrowdCache.Values)
            {
                if (material != null)
                {
                    material.SetFloat(LightGainId, gain);
                    material.SetFloat(AmbientId, ambient);
                }
            }
        }
        private static Shader _crowdShader;
        private static bool _crowdShaderChecked;
        private const string CrowdSpriteShaderName = "FootballCrowdSprite";
        private static Shader _crowdSpriteShader;
        private static bool _crowdSpriteChecked;

        /// <summary>Verdadero si este dispositivo puede dibujar la hinchada con la foto de <see cref="CrowdAtlas"/>; si no, quedan los muñecos de <see cref="GetCrowd"/>.</summary>
        public static bool CrowdSpriteAvailable
        {
            get
            {
                if (!_crowdSpriteChecked)
                {
                    _crowdSpriteChecked = true;
                    Shader shader = Resources.Load<Shader>(CrowdSpriteShaderName);
                    _crowdSpriteShader = shader != null && shader.isSupported ? shader : null;
                }

                return _crowdSpriteShader != null;
            }
        }

        /// <summary>Material nuevo para una hinchada dibujada con su foto, con la luz del público que fijó <see cref="SetCrowdLight"/>. Lo libera quien lo pide.</summary>
        /// <returns>El material, sin textura todavía.</returns>
        public static Material CreateCrowdSprite()
        {
            var material = new Material(_crowdSpriteShader);
            material.SetFloat(LightGainId, _crowdGain);
            material.SetFloat(AmbientId, _crowdAmbient);
            return material;
        }

        private const string ClothShaderName = "FootballCloth";
        private static Shader _clothShader;
        private static bool _clothChecked;

        /// <summary>Verdadero si este dispositivo puede dibujar las telas de la hinchada (<see cref="StandBanners"/>); si no, quedan las tablas de colores de siempre.</summary>
        public static bool ClothAvailable
        {
            get
            {
                if (!_clothChecked)
                {
                    _clothChecked = true;
                    Shader shader = Resources.Load<Shader>(ClothShaderName);
                    _clothShader = shader != null && shader.isSupported ? shader : null;
                }

                return _clothShader != null;
            }
        }

        /// <summary>Material nuevo para las telas de la hinchada, con la luz del público. Lo libera quien lo pide.</summary>
        /// <returns>El material, sin textura todavía.</returns>
        public static Material CreateCloth()
        {
            var material = new Material(_clothShader);
            material.SetFloat(LightGainId, _crowdGain);
            material.SetFloat(AmbientId, _crowdAmbient);
            return material;
        }

        private static bool _planarShadows = true;
        private static readonly int ShadowId = Shader.PropertyToID("_FootballShadow");
        private static readonly Dictionary<int, Material> PlayerCache = new Dictionary<int, Material>();
        private static Shader _playerShader;
        private static bool _playerShaderChecked;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int RimId = Shader.PropertyToID("_FootballRim");
        private static readonly int DirtId = Shader.PropertyToID("_FootballDirt");
        private static readonly int SweatId = Shader.PropertyToID("_FootballSweat");

        /// <summary>Verdadero si el shader de jugadores funciona en este dispositivo (permite agrupar piezas con color por vértice).</summary>
        public static bool PlayerShaderAvailable => PlayerShader() != null;

        /// <summary>
        /// Material para el cuerpo de los jugadores: luz de borde y suciedad (shader Football/Player).
        /// Si el dispositivo no admite ese shader, devuelve el material plano de <see cref="Get"/>.
        /// </summary>
        /// <param name="color">Color de la pieza.</param>
        public static Material GetPlayer(Color color)
        {
            Shader shader = PlayerShader();
            if (shader == null)
            {
                return Get(color);
            }

            Color32 c = color;
            int key = c.r | (c.g << 8) | (c.b << 16) | (c.a << 24);
            if (PlayerCache.TryGetValue(key, out Material cached))
            {
                return cached;
            }

            var material = new Material(shader);
            material.SetColor(BaseColorId, color);
            material.SetFloat("_Cull", 0f);
            material.renderQueue = PlayerRenderQueue;
            material.SetShaderPassEnabled(ShadowPassName, _planarShadows);
            PlayerCache[key] = material;
            return material;
        }

        /// <summary>
        /// Material del público, los bancos y los fotógrafos: el mismo cuerpo del shader de jugadores pero sin la pasada de sombra
        /// proyectada (<c>Football/Crowd</c>). Si ese shader no está, usa el de jugadores.
        /// </summary>
        /// <param name="color">Color base (blanco: los colores van por vértice).</param>
        public static Material GetCrowd(Color color)
        {
            if (!CrowdShaderAvailable)
            {
                return GetPlayer(color);
            }

            Color32 c = color;
            int key = c.r | (c.g << 8) | (c.b << 16) | (c.a << 24);
            if (CrowdCache.TryGetValue(key, out Material cached))
            {
                return cached;
            }

            var material = new Material(_crowdShader);
            material.SetColor(BaseColorId, color);
            material.SetFloat("_Cull", 0f);
            material.SetFloat(CrowdBounceId, 1f);
            material.SetFloat(LightGainId, _crowdGain);
            material.SetFloat(AmbientId, _crowdAmbient);
            CrowdCache[key] = material;
            return material;
        }

        /// <summary>
        /// Enciende o apaga la sombra proyectada de los jugadores (calidad MEDIA y ALTA). Apagada, la pasada no se dibuja y el disco de
        /// contacto de cada jugador hace de sombra.
        /// </summary>
        /// <param name="enabled">Verdadero para encenderla.</param>
        public static void SetPlanarShadows(bool enabled)
        {
            _planarShadows = enabled;
            // En WebGL el signo negativo pide solo el lote de sombras suaves, incluso de cerca.
            Shader.SetGlobalFloat(ShadowId, enabled ? _shadowDepth : SoftShadowsEnabled ? -_shadowDepth : 0f);
            foreach (Material m in PlayerCache.Values)
            {
                m.SetShaderPassEnabled(ShadowPassName, enabled);
            }
        }

        private static float _shadowDepth = 1f;

        /// <summary>Fuerza de la sombra proyectada según la luz del lugar: 1 es sol pleno; nublado, con lluvia o de noche es más clara.</summary>
        /// <param name="depth">Fuerza (0 a 1).</param>
        public static void SetShadowDepth(float depth)
        {
            _shadowDepth = depth;
            SetPlanarShadows(_planarShadows);
        }

        /// <summary>La sombra proyectada está encendida (los jugadores ocultan entonces su disco de contacto).</summary>
        public static bool PlanarShadowsEnabled => _planarShadows && PlayerShaderAvailable;

        /// <summary>Sombras suaves del navegador cuando el regulador baja la carga.</summary>
        public static bool SoftShadowsEnabled =>
#if BROWSER
            !_planarShadows && GraphicsQuality.Level > 0 && PlayerShaderAvailable;
#else
            false;
#endif

        /// <summary>Enciende o apaga la luz de borde de los jugadores (se apaga en calidad BAJA).</summary>
        /// <param name="enabled">Verdadero para encenderla.</param>
        public static void SetRim(bool enabled)
        {
            Shader.SetGlobalFloat(RimId, enabled ? 1f : 0f);
        }

        private static readonly int LightDirId = Shader.PropertyToID("_FootballLightDir");
        private static readonly int LightAmountId = Shader.PropertyToID("_FootballLightAmount");

        /// <summary>Luz direccional de los focos sobre jugadores y público (volumen sin luces reales).</summary>
        /// <param name="enabled">Falso en calidad baja (colores planos).</param>
        public static void SetLighting(bool enabled)
        {
            Vector3 toLight = new Vector3(-0.35f, 0.85f, -0.4f).normalized; // focos altos, desde el lado de la cámara
            Shader.SetGlobalVector(LightDirId, new Vector4(toLight.x, toLight.y, toLight.z, 0f));
            Shader.SetGlobalFloat(LightAmountId, enabled ? 1f : 0f);
        }

        /// <summary>Cuánta suciedad muestran botines y medias (0 limpio, 1 muy sucio).</summary>
        /// <param name="amount">Cantidad entre 0 y 1.</param>
        public static void SetDirt(float amount)
        {
            Shader.SetGlobalFloat(DirtId, Mathf.Clamp01(amount));
        }

        /// <summary>Cuánto brilla el sudor en la piel de los jugadores (0 al empezar, 1 al final).</summary>
        /// <param name="amount">Cantidad entre 0 y 1.</param>
        public static void SetSweat(float amount)
        {
            Shader.SetGlobalFloat(SweatId, Mathf.Clamp01(amount));
        }

        private static Shader PlayerShader()
        {
            if (_playerShaderChecked)
            {
                return _playerShader;
            }

            _playerShaderChecked = true;
            Shader shader = Resources.Load<Shader>(PlayerShaderName);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("El shader de jugadores no está disponible o no es compatible; se usa el material plano.");
                return null;
            }

            _playerShader = shader;
            PlayerAtlas.Publish();
            FaceAtlas.Publish();
            Shader.SetGlobalFloat(ShadowId, _planarShadows ? _shadowDepth : 0f);
            return _playerShader;
        }

        private static Material Template()
        {
            if (_template != null)
            {
                return _template;
            }

            _template = Resources.Load<Material>(TemplateName);
            if (_template != null && (_template.shader == null || !_template.shader.isSupported))
            {
                Debug.LogWarning("El shader del material base no es compatible con esta tarjeta de video; se usa uno de reserva.");
                _template = null;
            }

            if (_template == null)
            {
                Debug.LogWarning("Se crea un material base de reserva (falta Resources/" + TemplateName + ".mat o no es compatible).");
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null || !shader.isSupported)
                {
                    shader = Shader.Find("Unlit/Color");
                }

                if (shader == null)
                {
                    shader = Shader.Find("Sprites/Default");
                }

                _template = new Material(shader);
            }

            return _template;
        }
    }
}
