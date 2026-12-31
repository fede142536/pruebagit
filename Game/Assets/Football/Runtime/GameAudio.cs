using Football.Core.Common;
using UnityEngine;

namespace Football.Game
{
    /// <summary>De quién es la tribuna: decide qué se canta, cómo se grita un gol y con qué silbato se dirige (D-318).</summary>
    public enum CrowdStyle
    {
        /// <summary>Clubes argentinos y del resto de Sudamérica: temas de cancha y grito de gol propio.</summary>
        SouthAmerica,
        /// <summary>Boca Juniors de local: además, los temas de La 12.</summary>
        Boca,
        /// <summary>Clubes de España, Inglaterra e Italia: su ambiente, su festejo y sus silbatos, sin los temas de las hinchadas argentinas.</summary>
        Europe
    }

    /// <summary>
    /// Sonido del juego. Efectos (golpeo, silbato, palo, red) sintetizados al arrancar. Hinchada, grito de gol, temas de los partidos (La 12 con Boca de local) y música
    /// de los menús son archivos de <c>Resources/Audio</c> (registrados en <c>ASSETS_LICENSES.md</c>); si faltan, la hinchada vuelve a un
    /// murmullo sintético. Los clips se cargan una sola vez; durante el partido solo se reproducen.
    /// </summary>
    public sealed class GameAudio
    {
        private const int Rate = 22050;
        private const float CrowdBase = 0.22f;
        private const float CrowdNearGoal = 0.38f;
        private const float EuropeBase = 0.31f, EuropeNearGoal = 0.19f;  // en Europa no se cantan temas encima: la tribuna sola tiene que llenar la cancha
        private const float CrowdFade = 2f;
        private const float KickMinSpeed = 5f;      // m/s de cambio de velocidad para que suene un golpeo
        private const float KickFullSpeed = 28f;
        private const ulong NoiseSeed = 7;
        private const string AmbientPath = "Audio/crowd_ambient";
        private const string CheerPath = "Audio/crowd_cheer";
        // Audios de cada continente (D-318): se cargan al empezar el partido y se descargan al salir. Mientras no están (o si faltan), suenan los de siempre.
        private const string SouthShoutPath = "Audio/goal_shout_south";
        private const string EuropeAmbientPath = "Audio/europe_ambient", EuropeCheerPath = "Audio/europe_cheer";
        private const string EuropeWhistlePath = "Audio/europe_whistle", EuropeFinalWhistlePath = "Audio/europe_final_whistle";
        private static readonly string[] BocaPaths = { "Audio/boca_song_1", "Audio/boca_song_2", "Audio/boca_song_3", "Audio/boca_song_4" };
        private static readonly string[] SongPaths =
        {
            "Audio/songs/como_olvidar", "Audio/songs/para_no_olvidar", "Audio/songs/cuando_yo_muera", "Audio/songs/estas_para_ganar",
            "Audio/songs/no_me_arrepiento", "Audio/songs/mi_historia_entre_tus_dedos", "Audio/songs/bad_moon_rising",
            "Audio/songs/se_me_ha_perdido_un_corazon", "Audio/songs/y_dale_alegria", "Audio/songs/beso_a_beso",
            "Audio/songs/una_calle_nos_separa", "Audio/songs/el_negro_jose", "Audio/songs/dale_vieja_dale"
        };
        // Cantos propios (Tools/ChantMaker): suenan cuando el juego viene sin las grabaciones de hinchadas, como la página web.
        private static readonly string[] ChantPaths = { "Audio/canto_1", "Audio/canto_2", "Audio/canto_3" };
        private const float ChantSeconds = 50f;         // cada canto se repite este tiempo antes de pasar a otro
        private const float ChantGain = 0.34f;          // están grabados mucho más fuerte que los temas de La 12
        private const float BocaOwnSongChance = 0.75f;  // con Boca de local, tres de cada cuatro temas son de La 12 y el resto sale del repertorio general
        private const float SongGain = 0.55f;           // los temas de estudio suenan más bajos que las grabaciones de la hinchada
        private const float CheerSeconds = 6f, CheerLongSeconds = 10f;   // lo que dura el grito de gol antes de apagarse: más largo cuanto más importante
        private const float EchoDelay = 0.4f, EchoOffset = 1.6f, EchoPitch = 0.93f, EchoGain = 0.75f;   // segunda ola del grito: el resto del estadio, un instante después
        private const float GroanPitch = 0.7f, GroanSeconds = 1.8f, GroanGain = 0.75f;                // lamento de la hinchada con un gol visitante
        private const float HushLevel = 0.12f, HushFall = 2.2f, HushRise = 0.14f, HushMinSeconds = 2.5f, HushMaxSeconds = 5f;   // y el silencio que sigue
        private const float CheerFadeSeconds = 2f;
        private const float BocaFadeSeconds = 3f;       // los temas se encadenan con un fundido cruzado: nunca hay un hueco entre uno y otro
        private const float BocaGain = 0.8f;
        private const float ReactMinSeconds = 1.2f, ReactMaxSeconds = 2.4f;  // reacciones breves de la hinchada (ohh, protesta) tomadas del archivo del grito
        private const float ReactFadeSeconds = 0.35f;
        private const float ReactCooldown = 1.6f;                           // no se pisan unas con otras
        private const float ReactGain = 0.7f;
        private const float ProtestPitch = 0.82f;                           // la protesta suena más grave que el ¡ooh!
        private const float MusicGain = 0.6f;
        private const float MusicFadeSeconds = 1.2f;
        private const float MusicRetrySeconds = 20f;    // si no se pudo cargar ninguna canción de los menús (la página, sin internet), cuánto espera para probar otra vez

        private readonly GameSettings _settings;
        private readonly AudioSource _crowd;
        private readonly AudioSource _effects;
        private readonly AudioSource _cheerSource, _echoSource, _music;
        private readonly AudioSource[] _bocaSources = new AudioSource[2];   // dos voces: una termina mientras la otra entra
        private readonly float[] _bocaLevel = new float[2];
        private readonly float[] _voiceGain = new float[2];
        private readonly AudioClip[] _voiceClip = new AudioClip[2];          // lo que carga cada voz: se descarga al terminar para no ocupar memoria
        private ResourceRequest _nextRequest;                                 // el próximo tema se carga en segundo plano mientras suena el actual
        private string _nextPath, _lastPath, _currentPath;
        private int _menuTrack = -1, _menuFailures;
        private float _menuWait;
        private AudioClip _menuClip;
        private readonly AudioClip[] _ambient;          // un archivo de hinchada (o el sintético si falta)
        private readonly AudioClip _cheerClip;
        private readonly SeededRandom _presentationRng = new SeededRandom((ulong)System.Environment.TickCount); // solo presentación: no es azar de juego
        private AudioClip _ownAmbient, _ownCheer, _goalShout, _ownWhistle, _finalWhistle; // los del continente del dueño de casa (null: no tiene uno propio)
        private float _crowdBase = CrowdBase, _crowdNear = CrowdNearGoal;
        private CrowdStyle _style;
        private bool _matchRunning, _bocaFans, _bocaCrossing, _ownChants;
        private float _songTime;                                              // segundos que lleva sonando el tema actual
        private readonly AudioSource _react;
        private float _reactTimer, _reactLength, _reactIntensity, _reactCooldown;
        private int _bocaActive;
        private float _cheerGain = 1f, _cheerTimer, _echoTimer, _hushTimer, _hush = 1f, _musicTarget, _musicLevel;
        private readonly AudioClip _kick, _whistle, _longWhistle, _post, _net, _cheer, _studs;
        private readonly AudioSource _whistling, _applause;                    // la gente que chifla y la que aplaude: en bucle, con volumen propio
        private float _whistlingLevel, _applauseLevel;
        private const float StudsGain = 0.5f, MuffleRate = 5f, StudsSeconds = 2.4f;
        private const int StudSteps = 30;
        private float _muffled = 1f;
        private float _crowdTarget = CrowdBase;
        private float _crowdLevel;

        private float Fx => GameSettings.Volume(_settings.EffectsVolume);

        /// <summary>Crea las fuentes de sonido bajo el objeto indicado y genera los clips.</summary>
        /// <param name="owner">Objeto que lleva las fuentes de sonido.</param>
        /// <param name="settings">Ajustes (volumen del ambiente y de los efectos).</param>
        public GameAudio(GameObject owner, GameSettings settings)
        {
            _settings = settings;
            var rng = new SeededRandom(NoiseSeed);
            _crowd = owner.AddComponent<AudioSource>();
            _crowd.loop = true;
            _crowd.playOnAwake = false;
            _crowd.volume = 0f;
            AudioClip real = Resources.Load<AudioClip>(AmbientPath);
            _ambient = new[] { real != null ? real : SynthCrowd(rng) };
            _crowd.clip = _ambient[0];
            _cheerClip = Resources.Load<AudioClip>(CheerPath);
            _cheerSource = NewSource(owner, false);
            _echoSource = NewSource(owner, false);
            _bocaSources[0] = NewSource(owner, false);
            _bocaSources[1] = NewSource(owner, false);
            _react = NewSource(owner, false);
            _music = NewSource(owner, false);
            _effects = owner.AddComponent<AudioSource>();
            _effects.playOnAwake = false;

            _kick = SynthKick(rng);
            _whistle = SynthWhistle(0.35f, "Silbato");
            _longWhistle = SynthWhistle(1.1f, "SilbatoLargo");
            _post = SynthPost();
            _net = SynthNet(rng);
            _cheer = SynthCheer(rng);
            _studs = SynthStuds(rng);
            _whistling = NewSource(owner, true);
            _whistling.clip = SynthCrowdWhistles(rng);
            _applause = NewSource(owner, true);
            _applause.clip = SynthApplause(rng);
        }

        /// <summary>Volumen de la gente (0 a 1): baja cuando la cámara está adentro de la manga, como si la cancha sonara del otro lado de la lona.</summary>
        public float Muffle { get; set; } = 1f;

        /// <summary>Tapones sobre el piso duro: los dos equipos esperando o saliendo por la manga.</summary>
        public void Studs() => _effects.PlayOneShot(_studs, StudsGain * Fx);

        /// <summary>El grito de la hinchada cuando los equipos pisan la cancha.</summary>
        /// <param name="intensity">Fuerza, de 0 a 1: alarga el grito.</param>
        public void Welcome(float intensity)
        {
            Muffle = _muffled = 1f;
            Roar(intensity);
        }

        private static AudioSource NewSource(GameObject owner, bool loop)
        {
            AudioSource source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.volume = 0f;
            return source;
        }

        /// <summary>Empieza el ambiente de la hinchada (al empezar un partido).</summary>
        /// <param name="style">De quién es la cancha. En Sudamérica suenan temas al azar, uno tras otro y sin silencios (con Boca, tres de cada cuatro son de La 12);
        /// en Europa, solo su propio ambiente.</param>
        public void StartCrowd(CrowdStyle style)
        {
            _style = style;
            LoadOwnSounds();
            _crowdTarget = _crowdBase;
            _matchRunning = true;
            _bocaFans = style == CrowdStyle.Boca;
            _bocaCrossing = false;
            _bocaActive = 0;
            _bocaLevel[0] = _bocaLevel[1] = 0f;
            _lastPath = null;
            _nextRequest = null;
            _ownChants = false;
            if (_style != CrowdStyle.Europe)
            {
                StartSongs();
            }

            if (!_crowd.isPlaying)
            {
                PlayCrowd();
            }
        }

        /// <summary>Carga los sonidos propios del continente y elige con cuál arranca la tribuna.</summary>
        private void LoadOwnSounds()
        {
            UnloadOwnSounds();
            bool europe = _style == CrowdStyle.Europe;
            _crowdBase = europe ? EuropeBase : CrowdBase;
            _crowdNear = europe ? EuropeNearGoal : CrowdNearGoal;
            if (!europe)
            {
                _goalShout = Resources.Load<AudioClip>(SouthShoutPath);
                return;
            }

            _ownAmbient = Resources.Load<AudioClip>(EuropeAmbientPath);
            _ownCheer = Resources.Load<AudioClip>(EuropeCheerPath);
            _ownWhistle = Resources.Load<AudioClip>(EuropeWhistlePath);
            _finalWhistle = Resources.Load<AudioClip>(EuropeFinalWhistlePath);
            if (_ownAmbient != null)
            {
                _crowd.Stop();
                _crowd.clip = _ownAmbient;
            }
        }

        /// <summary>Descarga los sonidos del continente: entre partidos no ocupan memoria.</summary>
        private void UnloadOwnSounds()
        {
            if (_crowd.clip != _ambient[0])
            {
                _crowd.Stop();
                _crowd.clip = _ambient[0];
            }

            _cheerSource.clip = _echoSource.clip = null;
            Unload(ref _ownAmbient);
            Unload(ref _ownCheer);
            Unload(ref _goalShout);
            Unload(ref _ownWhistle);
            Unload(ref _finalWhistle);
        }

        private static void Unload(ref AudioClip clip)
        {
            if (clip != null)
            {
                Resources.UnloadAsset(clip);
            }

            clip = null;
        }

        /// <summary>El sonido propio si ya está cargado; si no (la página lo está bajando, o falta), el de siempre.</summary>
        private static AudioClip Ready(AudioClip own, AudioClip common) => own != null && own.loadState == AudioDataLoadState.Loaded ? own : common;

        /// <summary>La hinchada de fondo, desde un punto al azar para que no arranque siempre igual.</summary>
        private void PlayCrowd()
        {
            _crowd.time = _presentationRng.NextFloat() * Mathf.Max(0f, _crowd.clip.length - 1f);
            _crowd.Play();
        }

        private void StartSongs()
        {
            string first = PickSong(_bocaFans);
            _voiceClip[0] = Resources.Load<AudioClip>(first); // el primero se carga ya (en la pantalla de carga); los demás, en segundo plano
            if (_voiceClip[0] == null)
            {
                _ownChants = true; // esta versión no trae las grabaciones: canta la hinchada propia
                first = PickSong(_bocaFans);
                _voiceClip[0] = Resources.Load<AudioClip>(first);
            }

            StartSong(0, first, _bocaFans);
            PrefetchNext();
        }

        /// <summary>Detiene la hinchada, el grito y los cánticos (al salir del partido).</summary>
        public void StopCrowd()
        {

            _matchRunning = false;
            _crowd.Stop();
            _cheerSource.Stop();
            _echoSource.Stop();
            _cheerTimer = _echoTimer = _hushTimer = 0f;
            _hush = 1f;
            Muffle = _muffled = 1f;
            CrowdWhistling = CrowdApplause = _whistlingLevel = _applauseLevel = 0f;
            _whistling.Stop();
            _applause.Stop();
            _react.Stop();
            _bocaSources[0].Stop();
            _bocaSources[1].Stop();
            _bocaCrossing = false;
            if (_nextRequest != null && _nextRequest.isDone && _nextRequest.asset != null)
            {
                Resources.UnloadAsset(_nextRequest.asset); // el tema que se estaba precargando no queda en memoria sin dueño
            }

            _nextRequest = null;
            UnloadVoice(0);
            UnloadVoice(1);
            UnloadOwnSounds();
        }

        /// <summary>Música de los menús (suena en todo menos en el partido, pausa incluida). Entra y sale con fundido.</summary>
        /// <param name="on">Verdadero para que suene.</param>
        public void SetMenuMusic(bool on)
        {
            _musicTarget = on ? 1f : 0f;
            if (_musicTarget > 0f && !_music.isPlaying)
            {
                PlayNextMenuTrack();
            }
        }

        /// <summary>La canción no se pudo cargar: prueba con la siguiente encendida; si ya falló una vuelta entera, espera antes de insistir.</summary>
        private void SkipMissingMenuTrack()
        {
            _music.Stop();
            if (_menuClip != null)
            {
                Resources.UnloadAsset(_menuClip);
                _menuClip = null;
            }

            if (++_menuFailures >= MenuMusic.OnCount(_settings.MenuSongs))
            {
                _menuFailures = 0;
                _menuWait = MusicRetrySeconds;
                return;
            }

            PlayNextMenuTrack();
        }

        private void PlayNextMenuTrack()
        {
            AudioClip previous = _menuClip;
            int mask = _settings.MenuSongs;
            if (MenuMusic.OnCount(mask) == 0)
            {
                return; // la persona apagó todas las canciones
            }

            // Arranca por una encendida al azar y sigue con la próxima encendida, en orden y dando la vuelta.
            _menuWait = 0f;
            int track = _menuTrack < 0 ? _presentationRng.NextInt(0, MenuMusic.Count) : _menuTrack + 1;
            for (int k = 0; k < MenuMusic.Count; k++)
            {
                int candidate = (track + k) % MenuMusic.Count;
                if (MenuMusic.IsOn(mask, candidate))
                {
                    _menuTrack = candidate;
                    break;
                }
            }

            _menuClip = Resources.Load<AudioClip>(MenuMusic.Paths[_menuTrack]);
            if (previous != null && previous != _menuClip)
            {
                Resources.UnloadAsset(previous);
            }

            if (_menuClip != null)
            {
                _music.clip = _menuClip;
                _music.Play();
            }
        }

        /// <summary>Avanza los fundidos de la música y los tramos de cánticos (cada cuadro, también en los menús).</summary>
        /// <param name="deltaTime">Tiempo real transcurrido.</param>
        public void Tick(float deltaTime)
        {
            float step = deltaTime / MusicFadeSeconds;
            _musicLevel = Mathf.MoveTowards(_musicLevel, _musicTarget, step);
            _music.volume = _musicLevel * MusicGain * GameSettings.Volume(_settings.MusicVolume);
            if (_musicLevel <= 0f && _musicTarget <= 0f && _music.isPlaying)
            {
                _music.Stop();
            }
            else if (_musicTarget > 0f && _music.isPlaying && !MenuMusic.IsOn(_settings.MenuSongs, _menuTrack))
            {
                // La persona apagó la canción que suena: pasa a la próxima encendida (o se calla si no queda ninguna).
                _music.Stop();
                if (MenuMusic.OnCount(_settings.MenuSongs) > 0)
                {
                    PlayNextMenuTrack();
                }
            }
            else if (_musicTarget > 0f && _menuWait > 0f)
            {
                _menuWait -= deltaTime;
                if (_menuWait <= 0f)
                {
                    PlayNextMenuTrack();
                }
            }
            else if (_musicTarget > 0f && _menuTrack >= 0 && (_menuClip == null || Failed(_menuClip)) && MenuMusic.OnCount(_settings.MenuSongs) > 0)
            {
                SkipMissingMenuTrack();
            }
            else if (_musicTarget > 0f && !_music.isPlaying && !AudioListener.pause && MenuMusic.OnCount(_settings.MenuSongs) > 0)
            {
                _menuFailures = 0;
                PlayNextMenuTrack(); // terminó el tema (o se encendió alguna): sigue la próxima
            }
        }

        private void UpdateCheerAndChants(float deltaTime)
        {
            float stadium = GameSettings.Volume(_settings.StadiumVolume);
            if (_cheerTimer > 0f)
            {
                _cheerTimer -= deltaTime;
                float fade = Mathf.Clamp01(_cheerTimer / CheerFadeSeconds);
                _cheerSource.volume = stadium * _cheerGain * fade;
                if (_echoTimer > 0f)
                {
                    _echoTimer -= deltaTime;
                    if (_echoTimer <= 0f)
                    {
                        _echoSource.Play();
                    }
                }

                _echoSource.volume = stadium * _cheerGain * EchoGain * fade;
                if (_cheerTimer <= 0f)
                {
                    _cheerSource.Stop();
                    _echoSource.Stop();
                }
            }

            // Gol visitante: la hinchada y sus cantos se apagan de golpe y vuelven de a poco.
            _hushTimer -= deltaTime;
            _hush = Mathf.MoveTowards(_hush, _hushTimer > 0f ? HushLevel : 1f, (_hushTimer > 0f ? HushFall : HushRise) * deltaTime);

            float restraint = _style == CrowdStyle.Europe ? 0.55f : 1f;
            Loop(_whistling, CrowdWhistling, ref _whistlingLevel, stadium * WhistlingGain * restraint, deltaTime);
            Loop(_applause, CrowdApplause, ref _applauseLevel, stadium * ApplauseGain * restraint, deltaTime);
            _reactCooldown -= deltaTime;
            if (_react.isPlaying)
            {
                _reactTimer -= deltaTime;
                float reactFade = Mathf.Clamp01(Mathf.Min(_reactTimer, _reactLength - _reactTimer) / ReactFadeSeconds);
                _react.volume = stadium * ReactGain * _reactIntensity * reactFade;
                if (_reactTimer <= 0f)
                {
                    _react.Stop();
                }
            }

            UpdateBoca(deltaTime, stadium);
        }

        /// <summary>Elige el próximo tema al azar (sin repetir el anterior). Con Boca de local, <see cref="BocaOwnSongChance"/> de las veces es de La 12.</summary>
        private string PickSong(bool boca)
        {
            string[] source = _ownChants ? ChantPaths : boca && _presentationRng.NextFloat() < BocaOwnSongChance ? BocaPaths : SongPaths;
            string path = source[_presentationRng.NextInt(0, source.Length)];
            if (path == _lastPath)
            {
                path = source[(System.Array.IndexOf(source, path) + 1) % source.Length];
            }

            _lastPath = path;
            return path;
        }

        private void StartSong(int source, string path, bool boca)
        {
            AudioSource voice = _bocaSources[source];
            voice.clip = _voiceClip[source];
            _currentPath = path;
            _voiceGain[source] = _ownChants ? ChantGain : System.Array.IndexOf(BocaPaths, path) >= 0 ? BocaGain : SongGain;
            voice.loop = _ownChants; // duran unos segundos y están hechos para repetirse sin corte
            _songTime = 0f;
            _bocaLevel[source] = 0f;
            voice.volume = 0f;
            if (voice.clip != null)
            {
                voice.time = 0f;
                voice.Play();
            }
        }

        private void PrefetchNext()
        {
            _nextPath = PickSong(_bocaFans);
            _nextRequest = Resources.LoadAsync<AudioClip>(_nextPath);
        }

        private void UnloadVoice(int source)
        {
            AudioClip clip = _voiceClip[source];
            _voiceClip[source] = null;
            _bocaSources[source].clip = null;
            if (clip != null)
            {
                Resources.UnloadAsset(clip);
            }
        }

        /// <summary>
        /// Temas encadenados: cuando al que suena le quedan <see cref="BocaFadeSeconds"/> segundos, el siguiente (ya cargado en segundo plano) entra con un
        /// fundido cruzado y se descarga el anterior. No hay silencios entre temas ni durante el partido.
        /// </summary>
        private void UpdateBoca(float deltaTime, float stadium)
        {
            if (!_matchRunning || _style == CrowdStyle.Europe)
            {
                return;
            }

            AudioSource active = _bocaSources[_bocaActive];
            int other = 1 - _bocaActive;
            if (Failed(active.clip) || (_nextRequest != null && _nextRequest.isDone && Failed(_nextRequest.asset as AudioClip)))
            {
                SwitchToOwnChants();
                return;
            }

            if (active.clip != null && active.clip.loadState == AudioDataLoadState.Loading)
            {
                return; // la página web baja cada tema cuando hace falta: el fundido espera a que haya llegado
            }

            _songTime += deltaTime;
            bool ending = active.clip == null || !active.isPlaying || (_ownChants ? _songTime >= ChantSeconds : active.clip.length - active.time <= BocaFadeSeconds);
            if (!_bocaCrossing && ending && _nextRequest != null && _nextRequest.isDone)
            {
                _voiceClip[other] = _nextRequest.asset as AudioClip;
                string path = _nextPath;
                _nextRequest = null;
                if (_voiceClip[other] == null)
                {
                    PrefetchNext(); // el archivo no está: se intenta con otro
                    return;
                }

                StartSong(other, path, _bocaFans);
                _bocaCrossing = true;
            }

            float step = deltaTime / BocaFadeSeconds;
            _bocaLevel[_bocaActive] = Mathf.MoveTowards(_bocaLevel[_bocaActive], _bocaCrossing ? 0f : 1f, step);
            if (_bocaCrossing)
            {
                _bocaLevel[other] = Mathf.MoveTowards(_bocaLevel[other], 1f, step);
            }

            _bocaSources[0].volume = _bocaLevel[0] * stadium * _voiceGain[0] * _hush * _muffled;
            _bocaSources[1].volume = _bocaLevel[1] * stadium * _voiceGain[1] * _hush * _muffled;
            if (_bocaCrossing && _bocaLevel[_bocaActive] <= 0f)
            {
                active.Stop();
                UnloadVoice(_bocaActive);
                _bocaActive = other;
                _bocaCrossing = false;
                PrefetchNext();
            }
        }

        private static bool Failed(AudioClip clip) => clip != null && clip.loadState == AudioDataLoadState.Failed;

        /// <summary>Un tema no se pudo cargar (en la página web, sin internet): el resto del partido canta la hinchada propia, que viene adentro.</summary>
        private void SwitchToOwnChants()
        {
            _ownChants = true;
            _bocaCrossing = false;
            for (int i = 0; i < _bocaSources.Length; i++)
            {
                _bocaSources[i].Stop();
                _bocaLevel[i] = 0f;
                UnloadVoice(i);
            }

            if (_nextRequest != null && _nextRequest.asset != null)
            {
                Resources.UnloadAsset(_nextRequest.asset);
            }

            string path = PickSong(_bocaFans);
            _voiceClip[_bocaActive] = Resources.Load<AudioClip>(path);
            StartSong(_bocaActive, path, _bocaFans);
            PrefetchNext();
        }

        /// <summary>Volumen de la hinchada según lo cerca que está el balón de un arco (0 en el medio, 1 en la línea).</summary>
        public void UpdateCrowd(float closenessToGoal, float deltaTime)
        {
            float target = _crowdBase + _crowdNear * Mathf.Clamp01((closenessToGoal - 0.55f) / 0.45f);
            _crowdTarget = Mathf.Max(target, _crowdTarget - deltaTime * 0.3f); // tras un gol, el estruendo baja despacio
            _crowdLevel = Mathf.Lerp(_crowdLevel, _crowdTarget, 1f - Mathf.Exp(-CrowdFade * deltaTime));
            _muffled = Mathf.MoveTowards(_muffled, Muffle, MuffleRate * deltaTime);
            _crowd.volume = _crowdLevel * _hush * _muffled * GameSettings.Volume(_settings.StadiumVolume);
            if (Failed(_crowd.clip) && _crowd.clip != _ambient[0])
            {
                _crowd.Stop();
                _crowd.clip = _ambient[0]; // el ambiente propio no llegó (la página, sin internet): queda el de siempre
            }

            if (_matchRunning && !_crowd.isPlaying && !AudioListener.pause)
            {
                PlayCrowd();
            }

            UpdateCheerAndChants(deltaTime);
        }

        /// <summary>Golpeo del balón; el volumen depende de la fuerza.</summary>
        public void Kick(float speedChange)
        {
            if (speedChange >= KickMinSpeed)
            {
                _effects.PlayOneShot(_kick, Mathf.Clamp01(0.25f + speedChange / KickFullSpeed) * Fx);
            }
        }

        /// <summary>Reacción breve de la hinchada a una jugada (un ¡ooh! en un remate o una atajada, una protesta en una falta).</summary>
        /// <param name="intensity">Fuerza de 0 a 1.</param>
        /// <param name="protest">Verdadero para una protesta (más grave) y falso para un ¡ooh!.</param>
        public void React(float intensity, bool protest)
        {
            AudioClip reaction = Ready(_ownCheer, _cheerClip);
            if (reaction == null || !_matchRunning || _reactCooldown > 0f || _cheerSource.isPlaying)
            {
                return;
            }

            _reactLength = Mathf.Lerp(ReactMinSeconds, ReactMaxSeconds, _presentationRng.NextFloat());
            _react.clip = reaction;
            _react.time = _presentationRng.NextFloat() * Mathf.Max(0f, reaction.length - _reactLength);
            _react.pitch = protest ? ProtestPitch : 1f;
            _react.volume = 0f;
            _react.Play();
            _reactTimer = _reactLength;
            _reactIntensity = Mathf.Clamp01(intensity) * (_style == CrowdStyle.Europe ? 0.6f : 1f);
            _reactCooldown = ReactCooldown;
        }

        /// <summary>La gente en suspenso mientras se revisa una jugada: los cantos bajan y al decidir vuelven.</summary>
        /// <param name="on">Se está revisando.</param>
        public void Suspense(bool on)
        {
            _hushTimer = on ? TitleHushSeconds : 0f;
            _hush = on ? _hush : 1f;
        }

        /// <summary>Silbato corto (saque, falta, fuera de juego).</summary>
        public void Whistle() => _effects.PlayOneShot(Ready(_ownWhistle, _whistle), 0.6f * Fx);

        /// <summary>Silbato largo (fin de un tiempo, comienzo de la prórroga o de la tanda).</summary>
        public void LongWhistle() => _effects.PlayOneShot(Ready(_ownWhistle, _longWhistle), 0.7f * Fx);

        /// <summary>Final del partido: en Europa, los tres silbatos seguidos; en las demás canchas, el largo.</summary>
        public void FinalWhistle() => _effects.PlayOneShot(Ready(_finalWhistle, _longWhistle), 0.7f * Fx);

        /// <summary>Balón al palo: golpe metálico y lamento de la hinchada.</summary>
        public void Post()
        {
            _effects.PlayOneShot(_post, 0.8f * Fx);
            _crowdTarget = Mathf.Max(_crowdTarget, _crowdBase + _crowdNear);
        }

        /// <summary>Gol: la red y, según de quién sea, el estallido de la hinchada (que es toda del local) o su lamento y el silencio.</summary>
        /// <param name="host">El gol es del local.</param>
        /// <param name="intensity">Importancia del gol, de 0 a 1: alarga el grito o el silencio.</param>
        public void Goal(bool host, float intensity)
        {
            _effects.PlayOneShot(_net, 0.7f * Fx);
            if (!host)
            {
                _cheerTimer = _echoTimer = 0f;
                _cheerSource.Stop();
                _echoSource.Stop();
                _hushTimer = Mathf.Lerp(HushMinSeconds, HushMaxSeconds, intensity);
                _crowdTarget = _crowdBase;
                AudioClip reaction = Ready(_ownCheer, _cheerClip);
                if (reaction != null)
                {
                    _reactLength = _reactTimer = GroanSeconds;
                    _reactIntensity = GroanGain;
                    _reactCooldown = ReactCooldown + GroanSeconds;
                    _react.clip = reaction;
                    _react.time = _presentationRng.NextFloat() * Mathf.Max(0f, reaction.length - GroanSeconds);
                    _react.pitch = GroanPitch;
                    _react.volume = 0f;
                    _react.Play();
                }

                return;
            }

            Roar(intensity, _goalShout);
        }

        /// <summary>Terminó el partido y el usuario es campeón: si es de local la tribuna estalla y sigue cantando; de visitante, se queda muda.</summary>
        /// <param name="host">El campeón es el dueño de casa.</param>
        public void Champions(bool host)
        {
            if (host)
            {
                Roar(1f);
                return;
            }

            _hushTimer = TitleHushSeconds;
            _crowdTarget = _crowdBase;
        }

        /// <summary>Se levanta la copa: el estallido más grande de la noche, o apenas el de los propios si la gente es toda del rival.</summary>
        /// <param name="host">El campeón es el dueño de casa.</param>
        public void CupLifted(bool host)
        {
            if (host)
            {
                Roar(1f);
            }
            else
            {
                React(AwayCupCheer, false);
            }
        }

        /// <summary>Cuánta gente chifla (0 a 1): pidiendo la hora con el partido ganado, o enojada con la derrota.</summary>
        public float CrowdWhistling { get; set; }

        /// <summary>Cuánta gente aplaude (0 a 1).</summary>
        public float CrowdApplause { get; set; }

        /// <summary>Terminó el partido: la tribuna estalla o se calla, según cómo le fue al dueño de casa.</summary>
        /// <param name="cheer">Fuerza del grito (0 a 1); 0 si no hay nada que gritar.</param>
        /// <param name="hush">La gente se queda muda.</param>
        public void FullTime(float cheer, bool hush)
        {
            if (cheer > 0f)
            {
                Roar(cheer);
            }
            else if (hush)
            {
                _hushTimer = TitleHushSeconds;
                _crowdTarget = _crowdBase;
            }
        }

        private const float WhistlingGain = 0.24f, ApplauseGain = 0.65f, LoopRate = 0.85f;

        /// <summary>Un sonido de la gente que entra y sale de a poco.</summary>
        private static void Loop(AudioSource source, float target, ref float level, float gain, float deltaTime)
        {
            level = Mathf.MoveTowards(level, target, LoopRate * deltaTime);
            if (source.isPlaying != level > 0f)
            {
                if (level > 0f)
                {
                    source.time = source.clip.length * 0.28f;
                    source.Play();
                }
                else
                {
                    source.Stop();
                }
            }

            if (level > 0f)
            {
                source.volume = level * gain;
            }
        }

        private const float TitleHushSeconds = 60f, AwayCupCheer = 0.8f;

        /// <summary>El estallido de la hinchada, con su eco.</summary>
        /// <param name="intensity">Fuerza, de 0 a 1: alarga el grito.</param>
        /// <param name="shout">Lo que grita primero (el «¡gol!» sudamericano): el estadio lo sigue y se queda festejando. Null: grita y festeja con el mismo sonido.</param>
        private void Roar(float intensity, AudioClip shout = null)
        {
            _hushTimer = 0f;
            _hush = 1f;
            bool europe = _style == CrowdStyle.Europe;
            _cheerGain = europe ? Mathf.Lerp(0.46f, 0.66f, intensity) : 1f;
            AudioClip cheer = Ready(_ownCheer, _cheerClip);
            if (cheer != null)
            {
                _cheerSource.clip = Ready(shout, cheer);
                _echoSource.clip = cheer;
                _cheerSource.time = 0f;
                _cheerSource.volume = GameSettings.Volume(_settings.StadiumVolume) * _cheerGain;
                _cheerSource.Play();
                _echoSource.Stop();
                _echoSource.time = Mathf.Min(EchoOffset, cheer.length * 0.5f);
                _echoSource.pitch = EchoPitch;
                _echoSource.volume = 0f;
                _echoTimer = europe ? 0f : EchoDelay;
                _cheerTimer = Mathf.Lerp(CheerSeconds, CheerLongSeconds, intensity) * (europe ? 0.65f : 1f);
            }
            else
            {
                _effects.PlayOneShot(_cheer, GameSettings.Volume(_settings.StadiumVolume) * _cheerGain);
            }

            _crowdTarget = 1f;
        }

        // ---- Síntesis de los sonidos ------------------------------------------------------------------------------

        private static AudioClip Make(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Muchos tapones golpeando el piso a destiempo: cada uno es un chasquido corto con un cuerpo grave.</summary>
        private static AudioClip SynthStuds(IRandom rng)
        {
            var d = new float[(int)(Rate * StudsSeconds)];
            for (int k = 0; k < StudSteps; k++)
            {
                int at = (int)(d.Length * 0.95f * (k + rng.NextFloat()) / StudSteps), length = (int)(Rate * 0.05f);
                float gain = 0.25f + 0.55f * rng.NextFloat(), tone = 900f + 1500f * rng.NextFloat(), body = 140f + 60f * rng.NextFloat();
                for (int i = 0; i < length && at + i < d.Length; i++)
                {
                    float t = i / (float)Rate;
                    float click = (rng.NextFloat() * 2f - 1f) * Mathf.Exp(-t * 420f) + 0.5f * Mathf.Sin(2f * Mathf.PI * tone * t) * Mathf.Exp(-t * 260f);
                    d[at + i] += gain * (click + 0.45f * Mathf.Sin(2f * Mathf.PI * body * t) * Mathf.Exp(-t * 90f));
                }
            }

            for (int i = 0; i < d.Length; i++)
            {
                d[i] = Mathf.Clamp(d[i], -1f, 1f);
            }

            return Make("Tapones", d);
        }

        private static AudioClip SynthKick(IRandom rng)
        {
            var d = new float[(int)(Rate * 0.14f)];
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float freq = Mathf.Lerp(150f, 55f, t / 0.14f);
                phase += 2f * Mathf.PI * freq / Rate;
                float click = t < 0.006f ? (rng.NextFloat() * 2f - 1f) * (1f - t / 0.006f) : 0f;
                d[i] = (Mathf.Sin(phase) * Mathf.Exp(-t * 32f) + click * 0.6f) * 0.9f;
            }

            return Make("Golpeo", d);
        }

        private static AudioClip SynthWhistle(float seconds, string name)
        {
            var d = new float[(int)(Rate * seconds)];
            float phase = 0f, breath = 0f;
            var rng = new SeededRandom((ulong)d.Length);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, progress = t / seconds;
                float attack = Mathf.SmoothStep(0f, 1f, t / 0.027f);
                float release = Mathf.SmoothStep(0f, 1f, (seconds - t) / 0.11f);
                float trill = 0.72f + 0.23f * Mathf.Sin(2f * Mathf.PI * (25f * t + 3f * t * t));
                breath += 0.28f * (2f * rng.NextFloat() - 1f - breath);
                phase += 2f * Mathf.PI * (2440f + 230f * Mathf.Sin(progress * Mathf.PI) +
                    40f * Mathf.Sin(2f * Mathf.PI * 24f * t) + breath * 22f) / Rate;
                d[i] = (Mathf.Sin(phase) * 0.48f + Mathf.Sin(phase * 1.37f) * 0.17f +
                    Mathf.Sin(phase * 2f) * 0.05f + breath * 0.12f) * attack * release * trill;
            }

            return Make(name, d);
        }

        private static AudioClip SynthPost()
        {
            var d = new float[(int)(Rate * 0.7f)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 1870f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 3130f * t) * 0.4f) * Mathf.Exp(-t * 7f) * 0.6f;
            }

            return Make("Palo", d);
        }

        private static AudioClip SynthNet(IRandom rng)
        {
            var d = new float[(int)(Rate * 0.45f)];
            float low = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                low += 0.18f * ((rng.NextFloat() * 2f - 1f) - low);
                d[i] = low * Mathf.Exp(-t * 9f) * 1.6f;
            }

            return Make("Red", d);
        }

        /// <summary>Murmullo de estadio: ruido filtrado, con el final mezclado con el principio para que el bucle no se note.</summary>
        private static AudioClip SynthCrowd(IRandom rng)
        {
            const float seconds = 4f;
            var d = new float[(int)(Rate * seconds)];
            float a = 0f, b = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float white = rng.NextFloat() * 2f - 1f;
                a += 0.05f * (white - a);   // grave
                b += 0.25f * (white - b);   // voces
                float t = i / (float)Rate;
                float swell = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 0.5f * t);
                d[i] = (a * 2.2f + b * 0.5f) * swell;
            }

            int fade = Rate / 4;
            for (int i = 0; i < fade; i++)
            {
                float w = i / (float)fade;
                d[i] = d[i] * w + d[d.Length - fade + i] * (1f - w);
            }

            var loop = new float[d.Length - fade];
            System.Array.Copy(d, loop, loop.Length);
            return Make("Hinchada", loop);
        }

        /// <summary>Lleva un sonido a su volumen más alto sin que sature: el volumen con que suena lo pone la fuente.</summary>
        private static float[] Even(float[] d)
        {
            float peak = 0.001f;
            foreach (float v in d)
            {
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }

            for (int i = 0; i < d.Length; i++)
            {
                d[i] *= PeakLevel / peak;
            }

            return d;
        }

        private const float PeakLevel = 0.92f;

        /// <summary>La silbatina: muchos chiflidos distintos, cada uno con su tono que sube y baja. El final sigue en el principio para que el bucle no se note.</summary>
        private static AudioClip SynthCrowdWhistles(IRandom rng)
        {
            var samples = new float[(int)(Rate * 7.1f)];
            for (int person = 0; person < 22; person++)
            {
                int start = (int)(rng.NextFloat() * samples.Length);
                int length = (int)(Rate * (0.16f + 0.63f * rng.NextFloat()));
                float pitch = 1300f + 1560f * rng.NextFloat();
                float bend = -280f + 720f * rng.NextFloat();
                float gain = 0.015f + 0.055f * rng.NextFloat() * rng.NextFloat();
                float phase = 0f, wobble = 7f + 8f * rng.NextFloat();
                for (int i = 0; i < length; i++)
                {
                    float u = i / (float)length;
                    float envelope = Mathf.SmoothStep(0f, 1f, u * 7f) * Mathf.SmoothStep(0f, 1f, (1f - u) * 4f);
                    phase += 2f * Mathf.PI * (pitch + bend * Mathf.Sin(u * Mathf.PI) + 24f * Mathf.Sin(wobble * u)) / Rate;
                    float voice = Mathf.Sin(phase) + 0.16f * Mathf.Sin(phase * 2f + u);
                    samples[(start + i) % samples.Length] += voice * gain * envelope;
                }
            }

            return Make("Silbatina", Even(samples));
        }

        /// <summary>Palmas de distintos grupos, cada persona con su ritmo y el eco de la tribuna.</summary>
        private static AudioClip SynthApplause(IRandom rng)
        {
            var samples = new float[(int)(Rate * 6.7f)];
            for (int person = 0; person < 45; person++)
            {
                int start = (int)(rng.NextFloat() * samples.Length);
                float interval = 0.24f + 0.32f * rng.NextFloat();
                float gain = 0.025f + 0.15f * rng.NextFloat() * rng.NextFloat();
                int claps = rng.NextInt(4, 14);
                for (int c = 0; c < claps; c++)
                {
                    float decay = 25f + 45f * rng.NextFloat(), body = 0.12f + 0.32f * rng.NextFloat(), low = 0f;
                    float strength = gain * (0.65f + 0.55f * rng.NextFloat());
                    for (int i = 0; i < 300; i++)
                    {
                        float noise = 2f * rng.NextFloat() - 1f;
                        low += body * (noise - low);
                        float hand = (0.72f * low + 0.28f * noise) * strength * Mathf.Exp(-i / decay) * Mathf.Clamp01(i / 4f);
                        samples[(start + i) % samples.Length] += hand;
                        samples[(start + i + 733) % samples.Length] += hand * 0.19f;
                        samples[(start + i + 1297) % samples.Length] += hand * 0.11f;
                    }

                    start += (int)(Rate * interval * (0.75f + 0.5f * rng.NextFloat()));
                }
            }

            return Make("Aplauso", Even(samples));
        }

        private static AudioClip SynthCheer(IRandom rng)
        {
            const float seconds = 3f;
            var d = new float[(int)(Rate * seconds)];
            float b = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                b += 0.3f * ((rng.NextFloat() * 2f - 1f) - b);
                float envelope = Mathf.Clamp01(t / 0.25f) * Mathf.Exp(-Mathf.Max(0f, t - 0.8f) * 1.2f);
                d[i] = b * envelope * 1.4f;
            }

            return Make("Grito", d);
        }
    }
}
