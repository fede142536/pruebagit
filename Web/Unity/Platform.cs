// Pantalla, tiempo, entrada, sonido, archivos y recursos para la versión web.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Football.Web;

namespace UnityEngine
{
    public enum ScreenOrientation { AutoRotation, LandscapeLeft, LandscapeRight, Portrait }
    public enum FullScreenMode { ExclusiveFullScreen, FullScreenWindow, MaximizedWindow, Windowed }
    public enum SystemLanguage { English, Spanish }
    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad, SubsystemRegistration }

    /// <summary>Marca de arranque de Unity; aquí la página arranca el juego de forma explícita.</summary>
    [AttributeUsage(AttributeTargets.Method)] public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { } }
    [AttributeUsage(AttributeTargets.Field)] public sealed class SerializeFieldAttribute : Attribute { }

    /// <summary>Tamaño de la pantalla, en píxeles del lienzo.</summary>
    public static class Screen
    {
        public static int width { get; internal set; } = 1920;
        public static int height { get; internal set; } = 1080;
        public static float dpi { get; internal set; } = 320f;
        public static Rect safeArea { get; internal set; } = new Rect(0f, 0f, 1920f, 1080f);
        public static ScreenOrientation orientation { get; set; }
        public static bool autorotateToPortrait { get; set; }
        public static bool autorotateToPortraitUpsideDown { get; set; }
        public static bool autorotateToLandscapeLeft { get; set; }
        public static bool autorotateToLandscapeRight { get; set; }
        public static int sleepTimeout { set => Js.KeepAwake(value == SleepTimeout.NeverSleep ? 1 : 0); }
        public static bool fullScreen { get; set; }
        public static FullScreenMode fullScreenMode { get; set; }
        public static Resolution currentResolution => new Resolution { width = width, height = height };
        public static void SetResolution(int w, int h, FullScreenMode m) { }
        public static void SetResolution(int w, int h, bool full) { }
    }

    public struct Resolution { public int width, height; }
    public static class SleepTimeout { public const int NeverSleep = -1, SystemSetting = -2; }

    /// <summary>Reloj del juego.</summary>
    public static class Time
    {
        public static float deltaTime { get; internal set; }
        public static float unscaledDeltaTime { get; internal set; }
        public static float time { get; internal set; }
        public static float unscaledTime => time;
        public static int frameCount { get; internal set; }
        public static float timeScale { get; set; } = 1f;
        private static readonly System.Diagnostics.Stopwatch s_watch = System.Diagnostics.Stopwatch.StartNew();
        public static float realtimeSinceStartup => (float)s_watch.Elapsed.TotalSeconds;
    }

    /// <summary>Cuánto se trabajó en un fotograma (ms).</summary>
    public struct FrameTiming { public double cpuFrameTime, gpuFrameTime; }

    /// <summary>Medidor de trabajo por fotograma: el procesador lo mide <c>WebHost.Frame</c>; la placa de video, el navegador si lo permite.</summary>
    public static class FrameTimingManager
    {
        internal static double Cpu;
        public static void CaptureFrameTimings() { }
        public static uint GetLatestTimings(uint count, FrameTiming[] timings)
        {
            timings[0] = new FrameTiming { cpuFrameTime = Cpu, gpuFrameTime = Js.GpuTime() };
            return 1;
        }
    }

    /// <summary>Datos de la aplicación.</summary>
    public static class Application
    {
        public static string persistentDataPath => WebStorage.Folder;
        public static bool isMobilePlatform { get; internal set; } = true;
        public static bool isEditor => false;
        public static int targetFrameRate { get; set; } = 60;
        public static SystemLanguage systemLanguage { get; internal set; } = SystemLanguage.Spanish;
        public static string version => "web";
        public static void Quit() { }
        public static void OpenURL(string url) { }
    }

    /// <summary>Datos del dispositivo.</summary>
    public static class SystemInfo
    {
        public static string deviceModel => "Navegador";
        public static string operatingSystem => "Web";
        public static string graphicsDeviceName { get; internal set; } = "WebGL";
        public static int systemMemorySize { get; internal set; } = 4096;
    }

    /// <summary>Avisos: van a la consola del navegador.</summary>
    public static class Debug
    {
        public static void Log(object o) => Js.Log(0, Convert.ToString(o));
        public static void LogWarning(object o) => Js.Log(1, Convert.ToString(o));
        public static void LogError(object o) => Js.Log(2, Convert.ToString(o));
        public static void LogException(Exception e) => Js.Log(2, e.ToString());
    }

    public static class Handheld { public static void Vibrate() => Js.Vibrate(30); }

    /// <summary>Preferencias del jugador; se guardan junto con las partidas.</summary>
    public static class PlayerPrefs
    {
        private const string FileName = "prefs.txt";
        private static readonly Dictionary<string, string> s_values = new Dictionary<string, string>();
        private static string Path => System.IO.Path.Combine(WebStorage.Folder, FileName);

        internal static void Load()
        {
            s_values.Clear();
            if (!System.IO.File.Exists(Path)) return;
            foreach (string line in System.IO.File.ReadAllLines(Path))
            {
                int k = line.IndexOf('=');
                if (k > 0) s_values[line.Substring(0, k)] = Uri.UnescapeDataString(line.Substring(k + 1));
            }
        }

        public static void SetInt(string k, int v) => s_values[k] = v.ToString(CultureInfo.InvariantCulture);
        public static void SetFloat(string k, float v) => s_values[k] = v.ToString("R", CultureInfo.InvariantCulture);
        public static void SetString(string k, string v) => s_values[k] = v ?? string.Empty;
        public static int GetInt(string k, int d = 0) => s_values.TryGetValue(k, out string v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) ? i : d;
        public static float GetFloat(string k, float d = 0f) => s_values.TryGetValue(k, out string v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : d;
        public static string GetString(string k, string d = "") => s_values.TryGetValue(k, out string v) ? v : d;
        public static bool HasKey(string k) => s_values.ContainsKey(k);
        public static void DeleteKey(string k) => s_values.Remove(k);

        public static void Save()
        {
            var sb = new StringBuilder();
            foreach (var p in s_values) sb.Append(p.Key).Append('=').Append(Uri.EscapeDataString(p.Value)).Append('\n');
            System.IO.File.WriteAllText(Path, sb.ToString());
        }
    }

    // ------------------------------------------------------------------------------------------------ Entrada

    public enum TouchPhase { Began, Moved, Stationary, Ended, Canceled }
    public struct Touch { public int fingerId; public Vector2 position; public TouchPhase phase; }

    public enum KeyCode
    {
        None, Escape, Backspace, Return, LeftShift, RightShift, LeftControl, RightControl, LeftAlt, RightAlt, Space, Tab, UpArrow, DownArrow, LeftArrow, RightArrow, Delete,
        F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12, Alpha0, Alpha1, Alpha2, Alpha3, Alpha4, Alpha5, Alpha6, Alpha7, Alpha8, Alpha9,
        JoystickButton0, JoystickButton1, JoystickButton2, JoystickButton3, JoystickButton4, JoystickButton5, JoystickButton6, JoystickButton7, JoystickButton8, JoystickButton9,
        JoystickButton10, JoystickButton11, JoystickButton12, JoystickButton13, JoystickButton14, JoystickButton15, JoystickButton16, JoystickButton17, JoystickButton18, JoystickButton19,
        A, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z
    }

    /// <summary>Dedos, ratón y teclado del fotograma actual; los llena la página antes de cada fotograma.</summary>
    public static class Input
    {
        private const int MaxTouches = 10;
        private static readonly Touch[] s_touches = new Touch[MaxTouches];
        private static readonly bool[] s_ended = new bool[MaxTouches];
        private static readonly bool[] s_held = new bool[256], s_down = new bool[256];
        private static bool s_mouse, s_mouseDown, s_mouseUp;
        private static readonly StringBuilder s_typed = new StringBuilder();
        public static int touchCount { get; private set; }
        public static Vector2 mousePosition { get; private set; }
        public static Vector2 mouseScrollDelta { get; private set; }
        public static string inputString { get; private set; } = string.Empty;
        public static Touch GetTouch(int i) => s_touches[i];
        public static bool GetMouseButton(int b) => b == 0 && s_mouse;
        public static bool GetMouseButtonDown(int b) => b == 0 && s_mouseDown;
        public static bool GetMouseButtonUp(int b) => b == 0 && s_mouseUp;
        public static bool GetKey(KeyCode k) => s_held[(int)k];
        public static bool GetKeyDown(KeyCode k) => s_down[(int)k];

        /// <summary>Un dedo tocó, se movió o se levantó (0, 1, 2). Un toque que empieza y termina entre dos fotogramas se ve en ambos.</summary>
        internal static void OnTouch(int id, int kind, float x, float y)
        {
            int i = 0;
            while (i < touchCount && s_touches[i].fingerId != id) i++;
            if (i == touchCount)
            {
                if (kind != 0 || touchCount == MaxTouches) return;
                touchCount++;
                s_touches[i] = new Touch { fingerId = id, position = new Vector2(x, y), phase = TouchPhase.Began };
                s_ended[i] = false;
                return;
            }

            if (kind == 2)
            {
                if (s_touches[i].phase == TouchPhase.Began) s_ended[i] = true; // primero se ve el toque y, al otro fotograma, el final
                else s_touches[i].phase = TouchPhase.Ended;
                return;
            }

            s_touches[i].position = new Vector2(x, y);
        }

        internal static void OnMouse(int kind, float x, float y)
        {
            mousePosition = new Vector2(x, y);
            if (kind == 0) { s_mouse = true; s_mouseDown = true; }
            else if (kind == 2 && s_mouse) { s_mouse = false; s_mouseUp = true; }
        }

        internal static void OnWheel(float notches) => mouseScrollDelta += new Vector2(0f, notches);
        internal static void OnTyped(string text) => s_typed.Append(text);

        internal static void OnKey(string code, bool down)
        {
            KeyCode k = FromCode(code);
            if (k == KeyCode.None) return;
            if (down && !s_held[(int)k]) s_down[(int)k] = true;
            s_held[(int)k] = down;
        }

        private static KeyCode FromCode(string c)
        {
            if (c.Length == 4 && c.StartsWith("Key", StringComparison.Ordinal)) return KeyCode.A + (c[3] - 'A');
            if (c.Length == 6 && c.StartsWith("Digit", StringComparison.Ordinal)) return KeyCode.Alpha0 + (c[5] - '0');
            if (c.Length >= 2 && c[0] == 'F' && int.TryParse(c.Substring(1), out int f) && f >= 1 && f <= 12) return KeyCode.F1 + (f - 1);
            switch (c)
            {
                case "Escape": return KeyCode.Escape;
                case "Backspace": return KeyCode.Backspace;
                case "Enter": return KeyCode.Return;
                case "ShiftLeft": return KeyCode.LeftShift;
                case "ShiftRight": return KeyCode.RightShift;
                case "ControlLeft": return KeyCode.LeftControl;
                case "ControlRight": return KeyCode.RightControl;
                case "AltLeft": return KeyCode.LeftAlt;
                case "AltRight": return KeyCode.RightAlt;
                case "Space": return KeyCode.Space;
                case "Tab": return KeyCode.Tab;
                case "ArrowUp": return KeyCode.UpArrow;
                case "ArrowDown": return KeyCode.DownArrow;
                case "ArrowLeft": return KeyCode.LeftArrow;
                case "ArrowRight": return KeyCode.RightArrow;
                case "Delete": return KeyCode.Delete;
                default: return KeyCode.None;
            }
        }

        internal static void BeginFrame() { inputString = s_typed.Length > 0 ? s_typed.ToString() : string.Empty; s_typed.Clear(); }

        internal static void EndFrame()
        {
            for (int i = 0; i < touchCount; i++)
            {
                if (s_touches[i].phase == TouchPhase.Ended) { touchCount--; s_touches[i] = s_touches[touchCount]; s_ended[i] = s_ended[touchCount]; i--; }
                else s_touches[i].phase = s_ended[i] ? TouchPhase.Ended : TouchPhase.Stationary;
            }

            s_mouseDown = s_mouseUp = false;
            mouseScrollDelta = Vector2.zero;
            Array.Clear(s_down, 0, s_down.Length);
        }
    }

    /// <summary>Dibujo inmediato (solo lo usa el cursor del mando, que la web no tiene).</summary>
    public static class GUI { public static int depth { get; set; } public static void DrawTexture(Rect r, Texture t) { } }

    // ------------------------------------------------------------------------------------------------ Sonido

    /// <summary>Oído de la escena.</summary>
    public sealed class AudioListener : Behaviour
    {
        private static bool s_pause;
        private static float s_volume = 1f;
        public static bool pause { get => s_pause; set { if (s_pause != value) { s_pause = value; Js.AudioMaster(s_volume, s_pause ? 1 : 0); } } }
        public static float volume { get => s_volume; set { if (s_volume != value) { s_volume = value; Js.AudioMaster(s_volume, s_pause ? 1 : 0); } } }
    }

    /// <summary>Si el sonido ya se puede tocar (mismos valores que Unity).</summary>
    public enum AudioDataLoadState { Unloaded, Loading, Loaded, Failed }

    /// <summary>Sonido: muestras calculadas por el juego o un archivo del paquete.</summary>
    public sealed class AudioClip : Object
    {
        private static int s_ids;
        internal readonly int Id = ++s_ids;
        private float _length;
        public float length => _length > 0f ? _length : _length = Js.ClipLength(Id);
        public AudioDataLoadState loadState => _length > 0f ? AudioDataLoadState.Loaded : (AudioDataLoadState)Js.ClipState(Id);
        internal static AudioClip FromFile(string path) { var c = new AudioClip { name = path }; Js.ClipFile(c.Id, path); return c; }
        public static AudioClip Create(string name, int samples, int channels, int rate, bool stream) => new AudioClip { name = name, _length = samples / (float)rate, _rate = rate };
        private int _rate;
        public unsafe bool SetData(float[] data, int offset) { fixed (float* p = data) Js.ClipSamples(Id, (int)p, data.Length, _rate); return true; }
        internal override void Release() { Destroyed = true; Js.ClipFree(Id); }
    }

    /// <summary>Parlante: reproduce un sonido.</summary>
    public sealed class AudioSource : Behaviour
    {
        private static int s_ids;
        private readonly int _id = ++s_ids;
        private float _volume = 1f, _pitch = 1f, _at, _started;
        private bool _playing;
        public AudioClip clip { get; set; }
        public bool loop { get; set; }
        public bool playOnAwake { get; set; }
        public float volume { get => _volume; set { if (Mathf.Abs(_volume - value) > 0.002f || value == 0f && _volume != 0f) { _volume = value; Js.SourceVolume(_id, value); } } }
        public float pitch { get => _pitch; set => _pitch = value; }

        public float time
        {
            get => _playing ? _at + (Time.unscaledTime - _started) * _pitch : _at;
            set => _at = value;
        }

        public bool isPlaying
        {
            get
            {
                if (_playing && clip != null && clip.length <= 0f) _started = Time.unscaledTime; // todavía no llegó: empieza a contar cuando suene
                if (_playing && !loop && clip != null && clip.length > 0f && time >= clip.length) { _playing = false; _at = 0f; }
                return _playing;
            }
        }

        public void Play()
        {
            if (clip == null) return;
            _playing = true; _started = Time.unscaledTime;
            Js.SourcePlay(_id, clip.Id, _at, _pitch, _volume, loop ? 1 : 0);
        }

        public void Stop() { if (_playing) Js.SourceStop(_id); _playing = false; _at = 0f; }
        public void PlayOneShot(AudioClip c, float v = 1f) { if (c != null && v > 0f) Js.SourceShot(c.Id, v * _volume); }
    }

    // ------------------------------------------------------------------------------------------------ Recursos

    public sealed class TextAsset : Object { public string text { get; internal set; } public byte[] bytes { get; internal set; } }

    /// <summary>Carga en segundo plano; en la web el archivo ya viene en la página, así que termina en el acto.</summary>
    public sealed class ResourceRequest { public bool isDone => true; public Object asset { get; internal set; } }

    /// <summary>Archivos que la página trae adentro (los mismos de las carpetas Resources del juego).</summary>
    public static class Resources
    {
        private static readonly Dictionary<string, Object> s_cache = new Dictionary<string, Object>();

        public static T Load<T>(string path) where T : Object
        {
            string key = typeof(T).Name + ":" + path;
            if (s_cache.TryGetValue(key, out Object o) && !(o is null) && !o.Destroyed) return (T)o;
            T r = Make(typeof(T), path) as T;
            if (!(r is null)) s_cache[key] = r;
            return r;
        }

        public static ResourceRequest LoadAsync<T>(string path) where T : Object => new ResourceRequest { asset = Load<T>(path) };
        public static T[] LoadAll<T>(string path) where T : Object => Array.Empty<T>();
        public static T GetBuiltinResource<T>(string name) where T : Object => new Font(0) as T;
        public static void UnloadAsset(Object o) { if (o is AudioClip) Object.Destroy(o); }

        private static unsafe Object Make(Type type, string path)
        {
            if (type == typeof(Shader))
            {
                return path == "FootballPlayer" ? Shader.Make(path, Shader.Kind.Player) : path == "FootballCrowd" ? Shader.Make(path, Shader.Kind.Crowd)
                    : path == "FootballKit" ? Shader.Make(path, Shader.Kind.Kit) : path == "FootballCrowdSprite" ? Shader.Make(path, Shader.Kind.Fans)
                    : path == "FootballCloth" ? Shader.Make(path, Shader.Kind.Cloth) : null;
            }

            int size = Js.ResourceSize(path);
            if (size < 0) return null;
            if (type == typeof(Font)) return new Font(path.Contains("Italic") ? 2 : path.Contains("Condensed") ? 1 : 0) { name = path };
            if (type == typeof(AudioClip)) return AudioClip.FromFile(path);
            if (type != typeof(TextAsset) && type != typeof(Texture2D) && type != typeof(Sprite)) return null;
            var data = new byte[size];
#if BROWSER
            fixed (byte* p = data) Js.ResourceRead(path, (int)p);
#else
            data = Js.ResourceBytes(path);
#endif
            if (type == typeof(TextAsset))
            {
                int skip = size >= 3 && data[0] == 0xEF && data[1] == 0xBB ? 3 : 0;
                bool text = size > skip && (data[skip] == '{' || data[skip] == '[' || data[skip] == '#');
                return new TextAsset { name = path, bytes = data, text = text ? Encoding.UTF8.GetString(data, skip, size - skip) : string.Empty };
            }

            ImageSize(data, out int w, out int h);
            Texture2D image = Texture2D.FromFile(path, w, h);
            return type == typeof(Texture2D) ? (Object)image : Sprite.Create(image, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f));
        }

        // Ancho y alto según la cabecera del PNG o del JPG; los píxeles los decodifica el navegador.
        private static void ImageSize(byte[] b, out int w, out int h)
        {
            w = h = 1;
            if (b.Length > 24 && b[0] == 0x89) { w = b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19]; h = b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23]; return; }
            for (int i = 2; i + 9 < b.Length;)
            {
                int marker = b[i + 1], length = b[i + 2] << 8 | b[i + 3];
                if (marker >= 0xC0 && marker <= 0xC3) { h = b[i + 5] << 8 | b[i + 6]; w = b[i + 7] << 8 | b[i + 8]; return; }
                i += 2 + length;
            }
        }
    }

    /// <summary>JSON con campos públicos, como el de Unity (enumeraciones como número, campos que faltan sin tocar).</summary>
    public static class JsonUtility
    {
        public static T FromJson<T>(string s) { object o = Activator.CreateInstance(typeof(T)); FromJsonOverwrite(s, o); return (T)o; }

        public static void FromJsonOverwrite(string s, object target)
        {
            int at = 0;
            Fill(s, ref at, target);
        }

        public static string ToJson(object o, bool pretty = false) { var sb = new StringBuilder(); Write(sb, o); return sb.ToString(); }

        private static readonly Dictionary<Type, Dictionary<string, FieldInfo>> s_fields = new Dictionary<Type, Dictionary<string, FieldInfo>>();

        private static Dictionary<string, FieldInfo> FieldsOf(Type t)
        {
            if (s_fields.TryGetValue(t, out var map)) return map;
            map = new Dictionary<string, FieldInfo>();
            foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public)) if (!f.IsInitOnly && !f.IsNotSerialized) map[f.Name] = f;
            return s_fields[t] = map;
        }

        private static void Skip(string s, ref int i) { while (i < s.Length && (s[i] <= ' ' || s[i] == '\uFEFF')) i++; }

        private static void Expect(string s, ref int i, char c)
        {
            Skip(s, ref i);
            if (i >= s.Length || s[i] != c) throw new ArgumentException("JSON: se esperaba '" + c + "' en " + i);
            i++;
        }

        private static bool More(string s, ref int i, char close)
        {
            Skip(s, ref i);
            if (s[i] == ',') { i++; Skip(s, ref i); return true; }
            if (s[i] == close) { i++; return false; }
            throw new ArgumentException("JSON: separador inválido en " + i);
        }

        private static void Fill(string s, ref int i, object target)
        {
            Dictionary<string, FieldInfo> fields = FieldsOf(target.GetType());
            Expect(s, ref i, '{');
            Skip(s, ref i);
            if (s[i] == '}') { i++; return; }
            do
            {
                Skip(s, ref i);
                string key = ReadString(s, ref i);
                Expect(s, ref i, ':');
                if (fields.TryGetValue(key, out FieldInfo f))
                {
                    object v = Read(s, ref i, f.FieldType, f.GetValue(target));
                    if (v != null) f.SetValue(target, v);
                }
                else SkipValue(s, ref i);
            }
            while (More(s, ref i, '}'));
        }

        private static object Read(string s, ref int i, Type t, object current)
        {
            Skip(s, ref i);
            char c = s[i];
            if (c == 'n') { i += 4; return null; }
            if (t == typeof(string)) return ReadString(s, ref i);
            if (t == typeof(bool)) { bool v = c == 't'; i += v ? 4 : 5; return v; }
            if (t.IsEnum) return Enum.ToObject(t, (int)Number(s, ref i));
            if (t.IsPrimitive)
            {
                double n = Number(s, ref i);
                if (t == typeof(float)) return (float)n;
                if (t == typeof(int)) return (int)n;
                if (t == typeof(double)) return n;
                if (t == typeof(long)) return (long)n;
                if (t == typeof(byte)) return (byte)n;
                if (t == typeof(ulong)) return (ulong)n;
                if (t == typeof(uint)) return (uint)n;
                if (t == typeof(short)) return (short)n;
                throw new ArgumentException("JSON: tipo " + t);
            }

            if (c == '[')
            {
                bool array = t.IsArray;
                Type item = array ? t.GetElementType() : t.GetGenericArguments()[0];
                IList list = array ? null : (IList)Activator.CreateInstance(t);
                var items = new List<object>();
                i++;
                Skip(s, ref i);
                if (s[i] == ']') i++;
                else do { object v = Read(s, ref i, item, null); if (array) items.Add(v); else list.Add(v); } while (More(s, ref i, ']'));
                if (!array) return list;
                Array a = Array.CreateInstance(item, items.Count);
                for (int k = 0; k < items.Count; k++) if (items[k] != null) a.SetValue(items[k], k);
                return a;
            }

            object o = current ?? Activator.CreateInstance(t);
            Fill(s, ref i, o);
            return o;
        }

        private static double Number(string s, ref int i)
        {
            int from = i;
            while (i < s.Length && (s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E' || s[i] >= '0' && s[i] <= '9')) i++;
            return double.Parse(s.AsSpan(from, i - from), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static string ReadString(string s, ref int i)
        {
            if (s[i] != '"') throw new ArgumentException("JSON: se esperaba texto en " + i);
            int from = ++i;
            while (s[i] != '"' && s[i] != '\\') i++;
            if (s[i] == '"') return s.Substring(from, i++ - from);
            var sb = new StringBuilder(s, from, i - from, 64);
            while (s[i] != '"')
            {
                if (s[i] != '\\') { sb.Append(s[i++]); continue; }
                i++;
                char c = s[i++];
                if (c == 'u') { sb.Append((char)int.Parse(s.AsSpan(i, 4), NumberStyles.HexNumber)); i += 4; }
                else sb.Append(c == 'n' ? '\n' : c == 't' ? '\t' : c == 'r' ? '\r' : c == 'b' ? '\b' : c == 'f' ? '\f' : c);
            }

            i++;
            return sb.ToString();
        }

        private static void SkipValue(string s, ref int i)
        {
            Skip(s, ref i);
            if (s[i] == '"') { ReadString(s, ref i); return; }
            if (s[i] != '{' && s[i] != '[') { while (i < s.Length && s[i] != ',' && s[i] != '}' && s[i] != ']') i++; return; }
            int depth = 0;
            do
            {
                char c = s[i];
                if (c == '"') { ReadString(s, ref i); continue; }
                if (c == '{' || c == '[') depth++; else if (c == '}' || c == ']') depth--;
                i++;
            }
            while (depth > 0);
        }

        private static void Write(StringBuilder sb, object o)
        {
            switch (o)
            {
                case null: sb.Append("null"); return;
                case string t:
                    sb.Append('"');
                    foreach (char c in t) { if (c == '"' || c == '\\') sb.Append('\\').Append(c); else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c); }
                    sb.Append('"');
                    return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case Enum e: sb.Append(Convert.ToInt32(e)); return;
                case float f: sb.Append(f.ToString("R", CultureInfo.InvariantCulture)); return;
                case double d: sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); return;
                case IList list:
                    sb.Append('[');
                    for (int k = 0; k < list.Count; k++) { if (k > 0) sb.Append(','); Write(sb, list[k]); }
                    sb.Append(']');
                    return;
            }

            if (o.GetType().IsPrimitive) { sb.Append(Convert.ToString(o, CultureInfo.InvariantCulture)); return; }
            sb.Append('{');
            bool first = true;
            foreach (var f in FieldsOf(o.GetType()))
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(f.Key).Append("\":");
                object v = f.Value.GetValue(o);
                if (v == null && f.Value.FieldType == typeof(string)) sb.Append("\"\""); else Write(sb, v);
            }

            sb.Append('}');
        }
    }
}

namespace UnityEngine.Profiling
{
    /// <summary>Medición de memoria (panel de diagnóstico).</summary>
    public static class Profiler
    {
        // La memoria que ocupa la página. GC.GetTotalMemory no sirve: recorre todos los objetos y congela un teléfono de gama baja (D-225).
        public static long GetMonoUsedSizeLong() => Js.HeapMegabytes() * 1048576L;
        public static long GetTotalAllocatedMemoryLong() => GetMonoUsedSizeLong();
    }
}

namespace UnityEngine
{
    public enum TouchScreenKeyboardType { Default }

    /// <summary>Teclado del teléfono: la página abre un recuadro de texto y el juego lee lo escrito.</summary>
    public sealed class TouchScreenKeyboard
    {
        public enum Status { Visible, Done, Canceled, LostFocus }
        private static string s_text = string.Empty;
        private static Status s_status = Status.Done;
        public static bool isSupported => Application.isMobilePlatform;
        public string text { get => s_text; set => s_text = value; }
        public Status status => s_status;
        public bool active { get => s_status == Status.Visible; set { if (!value) Js.KeyboardClose(); } }
        public int characterLimit { get; set; }

        public static TouchScreenKeyboard Open(string text, TouchScreenKeyboardType type, bool autocorrection = false, bool multiline = false, bool secure = false, bool alert = false, string placeholder = "")
        {
            s_text = text ?? string.Empty;
            s_status = Status.Visible;
            Js.KeyboardOpen(s_text, placeholder ?? string.Empty);
            return new TouchScreenKeyboard();
        }

        /// <summary>La página avisa lo escrito: 0 sigue abierto, 1 listo, 2 cancelado.</summary>
        internal static void OnChange(string text, int state) { s_text = text; s_status = (Status)state; }
    }
}

namespace Unity.Profiling
{
    public struct ProfilerCategory { public static ProfilerCategory Render => default; public static ProfilerCategory Memory => default; public static ProfilerCategory Internal => default; }

    /// <summary>Contador de la tarjeta gráfica: la web no lo ofrece, así que nunca es válido.</summary>
    public struct ProfilerRecorder : System.IDisposable
    {
        public bool Valid => false;
        public long LastValue => 0;
        public static ProfilerRecorder StartNew(ProfilerCategory c, string name, int capacity = 1) => default;
        public void Dispose() { }
    }
}
