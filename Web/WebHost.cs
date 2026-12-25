using System;
using System.Collections.Generic;
using System.Reflection;
#if BROWSER
using System.Runtime.InteropServices.JavaScript;
#endif
using Football.Game;
using UnityEngine;
#if BROWSER
[assembly: System.Runtime.Versioning.SupportedOSPlatform("browser")]
#endif

namespace Football.Web
{
    /// <summary>Punto de contacto con la página: arranca el juego, le pasa los toques y dibuja cada fotograma.</summary>
    public static partial class WebHost
    {
        private const float MaxStep = 0.1f;            // si el navegador se frenó, el juego no salta más que esto
        private const float SyncSeconds = 1f;
        private static readonly UiPainter s_ui = new UiPainter();
        private static readonly ScenePainter s_scene = new ScenePainter();
        private static readonly List<(MonoBehaviour Owner, Action Update, Action Late)> s_scripts = new List<(MonoBehaviour, Action, Action)>();
        private static GameObject s_root;
        private static float s_sync;

        /// <summary>El programa no hace nada solo: la página llama a <see cref="Boot"/>.</summary>
        public static void Main() { }

        /// <summary>Anota un componente con código y llama a su Awake, como hace Unity al agregarlo.</summary>
        internal static void Register(MonoBehaviour script)
        {
            Type t = script.GetType();
            Bind(script, t, "Awake")?.Invoke();
            Action update = Bind(script, t, "Update"), late = Bind(script, t, "LateUpdate");
            if (update != null || late != null) s_scripts.Add((script, update, late));
        }

        private static Action Bind(object o, Type t, string method)
        {
            MethodInfo m = t.GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return m == null ? null : (Action)Delegate.CreateDelegate(typeof(Action), o, m);
        }

#if BROWSER
        [JSExport]
#endif
        internal static void Restore(string name, string base64) => WebStorage.Restore(name, base64);

#if BROWSER
        [JSExport]
#endif
        internal static void Setup(int width, int height, float left, float top, float right, float bottom, float dpi, bool mobile, string gpu, bool spanish)
        {
            if (Screen.width != width || Screen.height != height) s_ui.ForgetGlyphs();
            Screen.width = Math.Max(1, width);
            Screen.height = Math.Max(1, height);
            Screen.safeArea = new Rect(left, bottom, width - left - right, height - top - bottom);
            Screen.dpi = dpi;
            Application.isMobilePlatform = mobile;
            Application.systemLanguage = spanish ? SystemLanguage.Spanish : SystemLanguage.English;
            SystemInfo.graphicsDeviceName = gpu;
            RectTransform.LayoutVersion++;
        }

#if BROWSER
        [JSExport]
#endif
        internal static void Boot()
        {
            if (s_root != null) Clear(); // se subió una copia: el juego empieza de nuevo con esos archivos
            System.IO.Directory.CreateDirectory(WebStorage.Folder);
            PlayerPrefs.Load();
            s_root = new GameObject("FootballGame");
            s_root.AddComponent<GameRoot>();
        }

#if BROWSER
        [JSExport]
#endif
        internal static void Touch(int id, int kind, float x, float y) => Input.OnTouch(id, kind, x, y);
#if BROWSER
        [JSExport]
#endif
        internal static void Mouse(int kind, float x, float y) => Input.OnMouse(kind, x, y);
#if BROWSER
        [JSExport]
#endif
        internal static void Wheel(float notches) => Input.OnWheel(notches);
#if BROWSER
        [JSExport]
#endif
        internal static void Key(string code, bool down) => Input.OnKey(code, down);
#if BROWSER
        [JSExport]
#endif
        internal static void Typed(string text) => Input.OnTyped(text);
#if BROWSER
        [JSExport]
#endif
        internal static void Keyboard(string text, int state) => TouchScreenKeyboard.OnChange(text, state);
#if BROWSER
        [JSExport]
#endif
        internal static void GlyphsLost() => s_ui.ForgetGlyphs();

#if BROWSER
        [JSExport]
#endif
        internal static void Hidden(bool hidden)
        {
            Send("OnApplicationPause", hidden);
            Send("OnApplicationFocus", !hidden);
            WebStorage.Sync();
        }

        private static void Clear()
        {
            foreach (Component c in new List<Component>(Canvas.All)) UnityEngine.Object.Destroy(c.gameObject);
            foreach (Component c in new List<Component>(Camera.All)) UnityEngine.Object.Destroy(c.gameObject);
            foreach (Component c in new List<Component>(Renderer.All)) UnityEngine.Object.Destroy(c.gameObject);
            UnityEngine.Object.Destroy(s_root);
            s_scripts.Clear();
        }

        private static void Send(string method, bool value)
        {
            GameRoot root = s_root?.GetComponent<GameRoot>();
            if (root != null) typeof(GameRoot).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(root, new object[] { value });
        }

        /// <summary>Juega un partido de la máquina contra sí misma, sin dibujarlo (pruebas automáticas y grabación de los métodos que usa el motor).</summary>
        /// <param name="seed">Semilla.</param>
        /// <param name="indoor">3 contra 3 en cancha cerrada.</param>
        /// <param name="rain">Con lluvia.</param>
        /// <returns>Resultado y tiempo que tardó.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string Rehearse(int seed, bool indoor, bool rain)
        {
            const int guard = 200000;
            var config = indoor ? Football.Core.MatchCore.MatchConfig.CreateIndoor() : new Football.Core.MatchCore.MatchConfig();
            if (rain) config.ApplyWeather(Football.Core.Domain.MatchWeather.Rain);
            var rng = new Football.Core.Common.SeededRandom((ulong)seed);
            var shapes = indoor ? Football.Core.Domain.Formations.Indoor : Football.Core.Domain.Formations.All;
            const float rating = 72f;
            var home = Football.Core.MatchCore.RosterFactory.CreateTeam(rng.Fork("home"), "H", rating, shapes[seed % shapes.Length], config.Styles[seed % config.Styles.Length]);
            var away = Football.Core.MatchCore.RosterFactory.CreateTeam(rng.Fork("away"), "A", rating, shapes[(seed + 1) % shapes.Length], config.Styles[(seed + 2) % config.Styles.Length]);
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            var engine = new Football.Core.MatchCore.MatchEngine(config, rng.Fork("engine"), home, away, 3, 3) { ExtraTimeAllowed = true };
            for (int i = 0; i < guard && !engine.IsFinished; i++) engine.Tick();
            var report = engine.BuildReport();
            return report.HomeGoals + "-" + report.AwayGoals + " en " + (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000 / System.Diagnostics.Stopwatch.Frequency + " ms";
        }

        /// <summary>Textos a la vista con su lugar en la pantalla, para las pruebas automáticas.</summary>
#if BROWSER
        [JSExport]
#endif
        internal static string Labels()
        {
            s_ui.Labels = new System.Text.StringBuilder();
            s_ui.Paint();
            string all = s_ui.Labels.ToString();
            s_ui.Labels = null;
            return all;
        }

        /// <summary>Termina la grabación de métodos usados (ver Tools/build-web.sh); en el juego normal no hace nada.</summary>
#if BROWSER
        [JSExport]
#endif
        internal static void StopProfile() { }

        /// <summary>El perfilador entrega acá la lista de métodos usados.</summary>
        internal static unsafe void DumpProfile(ref byte data, int size, string extra) { fixed (byte* p = &data) Js.Profile((int)p, size); }

        /// <summary>Un fotograma: lógica, interfaz y dibujo.</summary>
#if BROWSER
        [JSExport]
#endif
        internal static void Frame(float seconds)
        {
            float dt = Mathf.Clamp(seconds, 0.001f, MaxStep);
            Time.deltaTime = Time.unscaledDeltaTime = dt;
            Time.time += dt;
            Time.frameCount++;
            Input.BeginFrame();
            for (int i = 0; i < s_scripts.Count; i++)
            {
                if (s_scripts[i].Owner.Destroyed) { s_scripts[i] = s_scripts[s_scripts.Count - 1]; s_scripts.RemoveAt(s_scripts.Count - 1); i--; continue; }
                if (s_scripts[i].Update != null && s_scripts[i].Owner.isActiveAndEnabled) s_scripts[i].Update();
            }

            for (int i = 0; i < s_scripts.Count; i++) if (s_scripts[i].Late != null && s_scripts[i].Owner.isActiveAndEnabled) s_scripts[i].Late();
            Input.EndFrame();
            s_scene.Paint();
            s_ui.Paint();
            Present();
            s_sync += dt;
            if (s_sync >= SyncSeconds) { s_sync = 0f; WebStorage.Sync(); }
        }

        private static unsafe void Present()
        {
            fixed (int* c = s_scene.Commands)
            fixed (int* v = s_ui.Vertices)
            fixed (int* b = s_ui.Batches)
            {
                Js.Present((int)c, s_scene.Count, (int)v, s_ui.VertexCount * 24, (int)b, s_ui.BatchCount, 1);
            }
        }

        /// <summary>Escala y suavizado que pide el perfil gráfico, para la página: escala × 100 + muestras.</summary>
#if BROWSER
        [JSExport]
#endif
        internal static int Quality() => Mathf.RoundToInt(QualitySettings.renderPipeline.renderScale * 100f) * 100 + QualitySettings.renderPipeline.msaaSampleCount;

        /// <summary>Fotogramas por segundo que pide el jugador en Ajustes.</summary>
#if BROWSER
        [JSExport]
#endif
        internal static int TargetFps() => Application.targetFrameRate;
    }
}
