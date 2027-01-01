using System;
using System.Linq;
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

        /// <summary>Con qué cuerpo se arman los jugadores («real» en calidad MEDIA o más, «liviano» en BAJA), para las pruebas automáticas.</summary>
#if BROWSER
        [JSExport]
#endif
        internal static string Body() => AthleteBody.Current != null ? "real" : "liviano";

        /// <summary>Con qué dificultad y a qué ritmo se juega el partido en curso, para probar los ajustes de la carrera (D-244).</summary>
        /// <returns>«dificultad minutos»: la posición en la lista de dificultades y los minutos reales que dura cada tiempo; vacío si no hay partido.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string Pace()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            object screen = typeof(GameRoot).GetField("_match", hidden)?.GetValue(s_root?.GetComponent<GameRoot>());
            var engine = typeof(MatchScreen).GetField("_engine", hidden)?.GetValue(screen) as Football.Core.MatchCore.MatchEngine;
            if (engine == null || !(typeof(MatchScreen).GetField("_speed", hidden)?.GetValue(screen) is float speed)) return string.Empty;
            return FormattableString.Invariant($"{Array.IndexOf(engine.Config.Difficulties, engine.Teams[1].Difficulty)} {engine.Config.Rules.HalfDuration / speed / 60f:F2}");
        }

        /// <summary>Deja fija la versión de la entrada y del final del partido, solo para las pruebas: el juego las va turnando.</summary>
        /// <param name="variant">Versión, o −1 para que vuelvan a turnarse.</param>
#if BROWSER
        [JSExport]
#endif
        internal static void ForceScene(int variant) => SceneRotation.Forced = variant;

        /// <summary>Arma un gol en el partido en curso para probar los festejos: pone a un jugador solo frente al arco y le hace patear.</summary>
        /// <param name="team">Equipo que convierte (0 o 1), o −1 para preguntar dónde se abrazan.</param>
        /// <param name="style">Festejo buscado (número de <see cref="Football.Core.MatchCore.CelebrationStyle"/>). Al preguntar: 0 el goleador, 1 los dos amigos.</param>
        /// <returns>Qué festejo va a salir, o por qué no se pudo; al preguntar, el lugar, el rumbo (grados), cuántos están abrazados y los segundos del festejo.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceGoal(int team, int style)
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            object screen = typeof(GameRoot).GetField("_match", hidden)?.GetValue(s_root?.GetComponent<GameRoot>());
            var engine = typeof(MatchScreen).GetField("_engine", hidden)?.GetValue(screen) as Football.Core.MatchCore.MatchEngine;
            if (team < 0) return engine == null ? string.Empty : Hugging(engine, style);
            if (engine == null || engine.Phase != Football.Core.MatchCore.MatchPhase.Playing) return "no hay juego en curso";
            var wanted = (Football.Core.MatchCore.CelebrationStyle)style;
            Football.Core.MatchCore.TeamState mine = engine.Teams[team], other = engine.Teams[1 - team];
            if (wanted == Football.Core.MatchCore.CelebrationStyle.Hurry) { other.Stats.Goals = mine.Stats.Goals + 2; engine.Config.Celebration.HurryFrom = 0f; }
            else if (wanted == Football.Core.MatchCore.CelebrationStyle.Quiet) mine.Stats.Goals = other.Stats.Goals + engine.Config.Celebration.QuietMargin;
            else mine.Stats.Goals = other.Stats.Goals;
            bool byTaste = wanted != Football.Core.MatchCore.CelebrationStyle.Hurry && wanted != Football.Core.MatchCore.CelebrationStyle.Quiet;
            for (uint order = 0; order < (byTaste ? (uint)Football.Core.MatchCore.GoalCelebration.RotatingCount : 1u); order++) // el festejo sale del orden del partido: se prueba con otro
            {
                if (byTaste) engine.CelebrationOrder = order;
                for (int i = mine.FirstOutfield; i < mine.Players.Length; i++)
                {
                    Football.Core.MatchCore.MatchPlayer p = mine.Players[i];
                    int own = mine.Stats.Goals + 1, against = other.Stats.Goals;
                    var party = Football.Core.MatchCore.GoalCelebration.Choose(engine.Config.Celebration, own - against, engine.Minute / (2f * engine.Config.Rules.MinutesPerHalf),
                        engine.CelebrationOrder, own + against);
                    if (p.SentOff || p == mine.Players[0] || party.Style != wanted) continue;
                    float end = mine.AttackDirection, line = engine.Pitch.HalfLength;
                    bool walls = engine.Pitch.Config.Walls;
                    float from = walls ? line * 0.4f : 10f, wing = System.MathF.Min(1f, engine.Pitch.HalfWidth / 34f);
                    foreach (Football.Core.MatchCore.MatchPlayer q in other.Players)
                    {
                        if (walls) engine.TestPlace(q, new Football.Core.Common.Vec2(0f, q.Pos.Y)); // en la cancha chica nadie queda en el medio
                        else if (System.MathF.Abs(q.Pos.Y) < 5f && q.Pos.X * end > line - 16f) engine.TestPlace(q, new Football.Core.Common.Vec2(q.Pos.X, q.Pos.Y < 0f ? -6f : 6f));
                    }

                    int near = 0;
                    foreach (Football.Core.MatchCore.MatchPlayer mate in mine.Players)
                    {
                        if (mate == p || mate == mine.Players[0] || near >= 6) continue; // seis compañeros acompañaban la jugada
                        engine.TestPlace(mate, new Football.Core.Common.Vec2(end * (line - (14f + 3f * near) * wing), (near % 2 == 0 ? 9f + near : -7f - near) * wing));
                        near++;
                    }

                    engine.TestPlace(p, new Football.Core.Common.Vec2(end * (line - from), walls ? 0f : 2f));
                    engine.TestKick(p, new Football.Core.Common.Vec3(end * 24f, walls ? 0f : -1f, walls ? 0.5f : 1.5f), true);
                    return p.Name + " " + party.Style + " " + party.Intensity + " " + party.Mates + " " + party.Seconds;
                }
            }

            return "ninguno festeja así";
        }

        private static string Hugging(Football.Core.MatchCore.MatchEngine engine, int who)
        {
            Football.Core.MatchCore.MatchPlayer first = who == 0 ? engine.Celebrator : engine.CelebrationFriend(0), other = who == 0 ? first : engine.CelebrationFriend(1);
            if (first == null || other == null) return string.Empty;
            int count = 0;
            string ring = string.Empty;
            foreach (Football.Core.MatchCore.MatchPlayer p in engine.Teams[first.Team].Players)
            {
                if (p.Action != Football.Core.MatchCore.PlayerAction.Hug || (p.Pos - first.Pos).Length > 1.2f) continue;
                count++;
                ring += FormattableString.Invariant($" {p.Name}:{(p.Pos - first.Pos).X:F2},{(p.Pos - first.Pos).Y:F2},{p.Heading * Mathf.Rad2Deg:F0},{p.Speed:F1}");
            }

            return FormattableString.Invariant($"{(first.Pos.X + other.Pos.X) * 0.5f:F2} {(first.Pos.Y + other.Pos.Y) * 0.5f:F2} {first.Heading * Mathf.Rad2Deg:F0} {count} {engine.CelebrationClock:F2}") + ring;
        }

        /// <summary>Manda la pelota afuera desde un rival para que haya un córner, y cuenta en qué está el saque.</summary>
        /// <param name="team">Equipo que saca el córner (0 o 1), o −1 para solo preguntar.</param>
        /// <param name="side">Banderín: 1 el del fondo, −1 el de este lado; 2 y −2, tiro libre lateral de ese lado; 5, un pase a un delantero adelantado (fuera de juego). Al preguntar, 9 dice dónde cae el centro.</param>
        /// <returns>«no hay juego en curso», «sale», «espera a la persona», «saca la máquina» o «se juega», y el minuto del partido.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceCorner(int team, int side)
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            object screen = typeof(GameRoot).GetField("_match", hidden)?.GetValue(s_root?.GetComponent<GameRoot>());
            var engine = typeof(MatchScreen).GetField("_engine", hidden)?.GetValue(screen) as Football.Core.MatchCore.MatchEngine;
            if (engine == null || (team >= 0 && engine.Phase != Football.Core.MatchCore.MatchPhase.Playing)) return "no hay juego en curso";
            if (team >= 0)
            {
                float end = engine.Teams[team].AttackDirection;
                if (side * side == 4)
                {
                    engine.TestStartSetPiece(Football.Core.MatchCore.RestartKind.FreeKick, team, new Football.Core.Common.Vec2(end * (engine.Pitch.HalfLength - 24f), side * 11f));
                    return "tiro libre";
                }

                if (side == 5)
                {
                    Football.Core.MatchCore.MatchPlayer passer = engine.Teams[team].Players[8], ahead = engine.Teams[team].Players[9];
                    engine.TestPlace(passer, new Football.Core.Common.Vec2(end * 14f, 2f));
                    engine.TestPlace(ahead, new Football.Core.Common.Vec2(end * 36f, 4f));
                    for (int i = 1; i < 11; i++) engine.TestPlace(engine.Teams[1 - team].Players[i], new Football.Core.Common.Vec2(end * (i < 5 ? 26f : 8f), (i % 2 == 0 ? 1f : -1f) * (10f + i)));
                    engine.TestPlaceBall(new Football.Core.Common.Vec3(passer.Pos.X + end, passer.Pos.Y, 0f), new Football.Core.Common.Vec3(end * 19f, 1.8f, 0f), passer);
                    engine.TestMarkPass(passer, ahead);
                    engine.TestFlagOffside(ahead);
                    return "pase al adelantado";
                }

                if (side == 6)
                {
                    Football.Core.MatchCore.MatchPlayer shooter = engine.Teams[team].Players[8], blocker = engine.Teams[team].Players[9], keeper = engine.Teams[1 - team].Players[0];
                    engine.TestPlace(shooter, new Football.Core.Common.Vec2(end * 34f, 1f));
                    engine.TestPlace(keeper, new Football.Core.Common.Vec2(end * 51f, -2f));
                    engine.TestPlace(blocker, new Football.Core.Common.Vec2(end * 47.5f, -1.4f));
                    for (int i = 1; i < 11; i++) engine.TestPlace(engine.Teams[1 - team].Players[i], new Football.Core.Common.Vec2(end * (i < 5 ? 40f : 20f), (i % 2 == 0 ? 1f : -1f) * (8f + i)));
                    engine.TestPlaceBall(new Football.Core.Common.Vec3(end * 34f, 1f, 0f), Football.Core.Common.Vec3.Zero, shooter); // si alguien la tenía, la suelta
                    engine.TestKick(shooter, new Football.Core.Common.Vec3(end * 28f, 3.3f, 2f), true);
                    return "remate con el arquero tapado";
                }

                engine.TestPlaceBall(new Football.Core.Common.Vec3(end * (engine.Pitch.HalfLength - 0.6f), side * 9f, 0.3f), new Football.Core.Common.Vec3(end * 9f, side * 2f, 0f), engine.Teams[1 - team].Players[3]);
                return "sale " + engine.Minute.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            bool corner = engine.Phase == Football.Core.MatchCore.MatchPhase.SetPiece && engine.CurrentRestart.Kind is Football.Core.MatchCore.RestartKind.Corner or Football.Core.MatchCore.RestartKind.FreeKick;
            if (team < 0 && side == 9) return engine.TryGetHeaderSpot(out Football.Core.Common.Vec2 drop) ? FormattableString.Invariant($"cae en {drop.X:F2} {drop.Y:F2}") : string.Empty;
            return (!corner ? "se juega " + (engine.HeaderChance(team == -1 ? 0 : 1) ? "centro " : string.Empty) + (engine.LastToucher != null ? engine.LastToucher.Action + " " : string.Empty) : engine.AwaitingHumanRestart ? "espera a la persona " : "saca la máquina ") + engine.Minute.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static Vector3 s_closeEye, s_closeAt;
        private static float s_closeField;

        /// <summary>Mira la cancha desde otro lugar, solo para sacar fotos de cerca en las pruebas: el juego no se entera.</summary>
        /// <param name="x">Dónde se pone la cámara, a lo largo de la cancha (m).</param>
        /// <param name="height">Su altura (m).</param>
        /// <param name="y">Dónde se pone, a lo ancho (m).</param>
        /// <param name="atX">Punto al que mira, a lo largo.</param>
        /// <param name="atHeight">Altura del punto al que mira.</param>
        /// <param name="atY">Punto al que mira, a lo ancho.</param>
        /// <param name="field">Ángulo de visión (grados); 0 vuelve a la cámara del juego.</param>
#if BROWSER
        [JSExport]
#endif
        internal static void CloseUp(float x, float height, float y, float atX, float atHeight, float atY, float field)
        {
            s_closeEye = new Vector3(x, height, y);
            s_closeAt = new Vector3(atX, atHeight, atY);
            s_closeField = field;
        }

        private static void NearDetail()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            object screen = typeof(GameRoot).GetField("_match", hidden)?.GetValue(s_root?.GetComponent<GameRoot>());
            object view = typeof(MatchScreen).GetField("_view", hidden)?.GetValue(screen);
            if (view != null && typeof(MatchView).GetField("_players", hidden)?.GetValue(view) is PlayerModel[] models)
            {
                foreach (PlayerModel model in models) model?.SetDetail(0);
            }
        }

        /// <summary>Patea al arco desde donde se pide, sin defensores en el medio, para probar las atajadas. Con distancia 0 solo cuenta cómo va.</summary>
        /// <param name="team">Equipo que patea.</param>
        /// <param name="metres">Distancia al arco (m); 0 para consultar.</param>
        /// <param name="y">Dónde cruza la línea, a lo ancho (m, 0 = el medio del arco).</param>
        /// <param name="z">A qué altura la cruza (m).</param>
        /// <param name="speed">Velocidad (m/s).</param>
        /// <returns>«no hay juego en curso», «sale», o la situación: arquero, balón, distancia entre los dos y si ya hubo atajada o gol.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceShot(int team, float metres, float y, float z, float speed)
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            object screen = typeof(GameRoot).GetField("_match", hidden)?.GetValue(s_root?.GetComponent<GameRoot>());
            var engine = typeof(MatchScreen).GetField("_engine", hidden)?.GetValue(screen) as Football.Core.MatchCore.MatchEngine;
            if (engine == null || (metres > 0f && engine.Phase != Football.Core.MatchCore.MatchPhase.Playing)) return "no hay juego en curso";
            Football.Core.MatchCore.MatchPlayer keeper = engine.Teams[1 - team].Players[0];
            if (metres <= 0f)
            {
                return FormattableString.Invariant($"arquero {keeper.Pos.X:F2} {keeper.Pos.Y:F2} {keeper.Action} pelota {engine.Ball.Pos.X:F2} {engine.Ball.Pos.Y:F2} {engine.Ball.Pos.Z:F2} a {Football.Core.Common.Vec2.Distance(engine.Ball.Pos.Horizontal, keeper.Pos):F2} m, atajadas {engine.Teams[1 - team].Stats.Saves}, goles {engine.Teams[team].Stats.Goals}{(engine.Owner == keeper ? ", en las manos" : string.Empty)}");
            }

            float goalX = engine.Teams[team].AttackDirection * engine.Pitch.HalfLength, end = Mathf.Sign(goalX);
            foreach (Football.Core.MatchCore.MatchPlayer p in engine.Players)
            {
                if (p != keeper && Mathf.Abs(p.Pos.Y) < 9f && end * p.Pos.X > end * goalX - metres - 4f) engine.TestPlace(p, new Football.Core.Common.Vec2(p.Pos.X, p.Pos.Y < 0f ? -12f : 12f));
            }

            Football.Core.MatchCore.MatchPlayer shooter = engine.Teams[team].Players[engine.Teams[team].Players.Length - 1];
            engine.TestPlace(shooter, new Football.Core.Common.Vec2(goalX - end * metres, 0f));
            engine.TestPlace(keeper, new Football.Core.Common.Vec2(goalX - end * 1.5f, 0f));
            float time = metres / speed;
            engine.TestKick(shooter, new Football.Core.Common.Vec3(end * speed, y / time, z / time + 0.5f * engine.Config.Ball.Gravity * time), true);
            return "sale";
        }

        /// <summary>Termina empatado el partido en curso y lo manda a los penales, para probar el festejo de una tanda ganada.</summary>
        /// <returns>Vacío mientras se patea; «0» o «1», el equipo que la ganó.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceShootout()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            object screen = typeof(GameRoot).GetField("_match", hidden)?.GetValue(s_root?.GetComponent<GameRoot>());
            var engine = typeof(MatchScreen).GetField("_engine", hidden)?.GetValue(screen) as Football.Core.MatchCore.MatchEngine;
            if (engine == null) return "sin partido";
            if (engine.ShootoutDecided) return engine.Celebrator != null ? engine.Celebrator.Team.ToString() : "nadie";
            if (!engine.ShootoutActive && !engine.IsFinished)
            {
                engine.Teams[0].Stats.Goals = engine.Teams[1].Stats.Goals;
                typeof(MatchScreen).GetField("_knockout", hidden)?.SetValue(screen, true);
                typeof(Football.Core.MatchCore.MatchEngine).GetProperty("Phase", hidden)?.SetValue(engine, Football.Core.MatchCore.MatchPhase.Finished);
            }

            return string.Empty;
        }

        /// <summary>Para las pruebas automáticas: empieza ya un partido contra ese rival, de local o en su cancha, como pasa en la carrera.</summary>
        /// <param name="team">Equipo del usuario; vacío para seguir con el elegido.</param>
        /// <param name="rival">Nombre del rival.</param>
        /// <param name="home">El usuario es local.</param>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceMatch(string team, string rival, bool home)
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            if (!(typeof(GameRoot).GetField("_match", hidden)?.GetValue(s_root?.GetComponent<GameRoot>()) is MatchScreen screen)) return "sin partido";
            Football.Core.Data.TeamDefinition own = System.Array.Find(TeamCatalog.AllTeams, t => t.Name == team) ?? (Football.Core.Data.TeamDefinition)typeof(MatchScreen).GetField("_homeTeam", hidden).GetValue(screen);
            Football.Core.Data.TeamDefinition other = System.Array.Find(TeamCatalog.AllTeams, t => t.Name == rival);
            if (other == null) return "no existe " + rival;
            Football.Core.Data.KitPairing kits = home ? KitColors.Pair(own, other) : KitColors.Pair(other, own);
            KitColors ownKit = KitColors.From(Football.Core.Data.KitContrast.KitOf(own, home ? kits.First : kits.Second)), otherKit = KitColors.From(Football.Core.Data.KitContrast.KitOf(other, home ? kits.Second : kits.First));
            StadiumLook look = StadiumLook.Full;
            look.Weather = (Football.Core.Domain.MatchWeather)s_weather;
            if (s_trays != null)
            {
                look.Name = own.Name;
                look.Capacity = s_seats;
                look.Built = s_trays;
            }

            look.Paint = s_paint;
            if (s_wear >= 0f) look.Conditions = new Football.Core.Domain.MatchConditions { Var = true, Referee = "Prueba", PitchWear = s_wear };
            return screen.BeginCareer(own, other, null, null, ownKit, otherKit, 1, 3, look, home) ? string.Empty : screen.LastError;
        }

        /// <summary>Para las pruebas automáticas: pintura del estadio del próximo <see cref="ForceMatch"/> (D-357).</summary>
        /// <param name="wall">Paredes y frentes.</param>
        /// <param name="seats">Butacas.</param>
        /// <param name="accent">Segundo color.</param>
        /// <param name="upkeep">Estado (0–1).</param>
        /// <param name="standing">Tribunas de pie (−1 = las de siempre).</param>
#if BROWSER
        [JSExport]
#endif
        internal static void ForcePaint(string wall, string seats, string accent, float upkeep, int standing) =>
            s_paint = new Football.Core.Data.StandPaint { Wall = wall, Seats = seats, Accent = accent, Upkeep = upkeep, Standing = standing };

        private static Football.Core.Data.StandPaint s_paint;

        /// <summary>Para las pruebas automáticas: clima del próximo <see cref="ForceMatch"/> (D-341).</summary>
        /// <param name="weather">0 sol, 1 nublado, 2 lluvia, 3 noche.</param>
#if BROWSER
        [JSExport]
#endif
        internal static void ForceWeather(int weather) => s_weather = weather;

        /// <summary>Para las pruebas automáticas: medidas del estadio del partido en curso (D-341).</summary>
        /// <returns>Escalones de cada tribuna y triángulos fijos, o los errores al construirlo.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string StadiumInfo()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            object screen = typeof(GameRoot).GetField("_match", hidden)?.GetValue(s_root?.GetComponent<GameRoot>());
            return typeof(MatchScreen).GetField("_view", hidden)?.GetValue(screen) is MatchView view ? view.StadiumSummary + (view.BuildErrors.Length > 0 ? " ERROR " + view.BuildErrors : string.Empty) : "sin partido";
        }

        /// <summary>Para las pruebas automáticas: cámara fija mirando el estadio (D-341). Con las dos puntas en el mismo lugar vuelve la del juego.</summary>
#if BROWSER
        [JSExport]
#endif
        internal static void ForceEye(float x, float y, float z, float toX, float toY, float toZ)
        {
            s_target = new Vector3(toX, toY, toZ);
            var eye = new Vector3(x, y, z);
            s_eye = eye == s_target ? (Vector3?)null : eye;
        }

        private static Vector3? s_eye;
        private static Vector3 s_target;
        private static int s_weather;
        private static float s_wear = -1f;
        private static Football.Core.Data.StandBuild s_trays;
        private static int s_seats;

        /// <summary>Para las pruebas automáticas: el próximo <see cref="ForceMatch"/> se juega con esas bandejas agregadas y esa capacidad de hoy (D-347); capacidad 0, sin obras.</summary>
#if BROWSER
        [JSExport]
#endif
        internal static void ForceTrays(int far, int near, int left, int right, int seats, int capacity)
        {
            s_seats = capacity;
            s_trays = capacity > 0 ? new Football.Core.Data.StandBuild() : null;
            s_trays?.Add(new[] { far, near, left, right }, seats);
        }

        /// <summary>Para las pruebas automáticas: a las obras del estadio les queda una semana.</summary>
        /// <returns>Vacío, o por qué no se pudo.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceWorks()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            Football.Core.Career.CareerSession session = (typeof(GameRoot).GetField("_career", hidden)?.GetValue(s_root?.GetComponent<GameRoot>()) as CareerController)?.Session;
            if (session == null) return "no hay carrera";
            foreach (Football.Core.Management.RemodelWork w in session.UserStadium.Works) w.RemainingWeeks = 1;
            return string.Empty;
        }

        /// <summary>Para las pruebas automáticas: desgaste del césped del próximo <see cref="ForceMatch"/> (D-335); negativo, el de siempre.</summary>
#if BROWSER
        [JSExport]
#endif
        internal static void ForceWear(float wear) => s_wear = wear;

        /// <summary>Para las pruebas automáticas: deja la cancha del club de la carrera con ese desgaste (D-335).</summary>
#if BROWSER
        [JSExport]
#endif
        internal static string ForcePitch(float wear)
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            Football.Core.Career.CareerSession session = (typeof(GameRoot).GetField("_career", hidden)?.GetValue(s_root?.GetComponent<GameRoot>()) as CareerController)?.Session;
            if (session == null) return "no hay carrera";
            ((System.Collections.Generic.Dictionary<int, float>)typeof(Football.Core.Career.CareerSession).GetField("_pitchWear", hidden).GetValue(session))[session.Data.UserClubId] = wear;
            return string.Empty;
        }

        /// <summary>Para las pruebas automáticas: arma una jugada que termina en el VAR (D-334).</summary>
        /// <param name="kind">«anulado», «justo» (gol que vale por centímetros), «adentro», «afuera», «nohay» (penal que no era) o «roja».</param>
        /// <param name="team">Equipo del gol o de la falta recibida.</param>
        /// <returns>Vacío si se pudo.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceReview(string kind, int team)
        {
            if (!(Match(out _) is Football.Core.MatchCore.MatchEngine engine) || engine.Phase != Football.Core.MatchCore.MatchPhase.Playing) return "no está en juego";
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            System.Type type = typeof(Football.Core.MatchCore.MatchEngine);
            if (kind == "anulado" || kind == "justo")
            {
                string goal = ForceGoal(team, 1);
                type.GetField("_lineTeam", hidden).SetValue(engine, team);
                type.GetField("_linePlayer", hidden).SetValue(engine, engine.Teams[team].Players[9].Index);
                type.GetField("_lineMargin", hidden).SetValue(engine, kind == "anulado" ? 0.24f : -0.11f);
                type.GetField("_lineTick", hidden).SetValue(engine, engine.TickCount);
                type.GetField("_lineSpot", hidden).SetValue(engine, new Football.Core.Common.Vec2(engine.Teams[team].AttackDirection * 38f, 6f));
                return goal.StartsWith("n") ? goal : string.Empty;
            }

            Football.Core.MatchCore.VarConfig v = engine.Config.Var;
            Football.Core.MatchCore.CardConfig cards = engine.Config.Cards;
            (float edge, float soft, float softOver, float yellow, float red, float cardRed, float cardYellow, float stand) = (v.EdgeError, v.SoftPenaltyReview, v.SoftPenaltyOverturn, v.YellowReview, v.RedReview, cards.RedSlideBehind, cards.SlideBehind, cards.Standing);
            bool box = kind != "roja";
            float end = engine.Teams[team].AttackDirection, area = engine.Pitch.HalfLength - engine.Config.Pitch.PenaltyAreaDepth;
            float x = kind == "adentro" ? area + 0.3f : kind == "afuera" ? area - 0.3f : kind == "nohay" ? area + 6f : 5f;
            var victim = engine.Teams[team].Players[9]; var fouler = engine.Teams[1 - team].Players.Skip(2).First(p => p.Yellows == 0); // con una amarilla sería la segunda, y esa no se revisa
            foreach (Football.Core.MatchCore.MatchPlayer p in engine.Players) engine.TestPlace(p, engine.TestAnchor(p, p.Team == team));
            engine.TestPlace(victim, new Football.Core.Common.Vec2(end * x, 7f)); engine.TestPlace(fouler, new Football.Core.Common.Vec2(end * (x + (box ? 1f : -1f)), 7.5f)); engine.TestGiveBall(victim);
            v.EdgeError = kind == "adentro" ? 1f : 0f; v.SoftPenaltyReview = v.SoftPenaltyOverturn = v.YellowReview = 1f; cards.RedSlideBehind = 0f; cards.SlideBehind = 9f; cards.Standing = 0f;
            if (kind == "afuera") v.EdgeError = 1f;
            float advantage = engine.Config.Moves.AdvantageMinProgress; engine.Config.Moves.AdvantageMinProgress = 2f; cards.LastMan = false;
            engine.TestCommitFoul(fouler, victim, box ? Football.Core.MatchCore.FoulKind.Standing : Football.Core.MatchCore.FoulKind.SlideBehind);
            (v.EdgeError, v.SoftPenaltyReview, v.SoftPenaltyOverturn, v.YellowReview, v.RedReview, cards.RedSlideBehind, cards.SlideBehind, cards.Standing) = (edge, soft, softOver, yellow, red, cardRed, cardYellow, stand);
            engine.Config.Moves.AdvantageMinProgress = advantage; cards.LastMan = true;
            return engine.Phase == Football.Core.MatchCore.MatchPhase.Review ? string.Empty : "no se revisó: " + engine.Phase;
        }

        /// <summary>Para las pruebas automáticas: estado del VAR: fase, si ya hay veredicto, revisiones, goles y si se ve la toma.</summary>
#if BROWSER
        [JSExport]
#endif
        internal static string VarInfo()
        {
            if (!(Match(out MatchScreen screen) is Football.Core.MatchCore.MatchEngine engine)) return "x";
            var view = typeof(MatchScreen).GetField("_view", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(screen) as MatchView;
            return engine.Phase + (engine.VerdictShown ? " 1 " : " 0 ") + engine.Reviews + " " + engine.Teams[0].Stats.Goals + " " + engine.Teams[1].Stats.Goals + (view != null && view.VarScene ? " 1" : " 0");
        }

        /// <summary>Para las pruebas automáticas y los videos: quién tiene la pelota y a qué distancia (m) están los rivales de campo más cercanos (D-254).</summary>
        /// <returns>«equipo x y dirección | d1 d2 d3…», con los rivales de más cerca a más lejos; vacío si nadie la tiene o no se está jugando.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string PressInfo()
        {
            if (!(Match(out _) is Football.Core.MatchCore.MatchEngine engine) || engine.Phase != Football.Core.MatchCore.MatchPhase.Playing || engine.Owner == null) return string.Empty;
            Football.Core.MatchCore.MatchPlayer owner = engine.Owner;
            int team = System.Array.IndexOf(engine.Teams[0].Players, owner) >= 0 ? 0 : 1;
            float[] gaps = engine.Teams[1 - team].Players.Skip(1).Select(p => Football.Core.Common.Vec2.Distance(p.Pos, owner.Pos)).OrderBy(d => d).ToArray();
            return FormattableString.Invariant($"{team} {owner.Pos.X:F1} {owner.Pos.Y:F1} {engine.Teams[team].AttackDirection} | ") + string.Join(" ", gaps.Select(d => d.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)));
        }

        /// <summary>Para los videos: los dos equipos se paran en su dibujo y el jugador de campo más cercano a un punto queda con la pelota (D-254).</summary>
        /// <param name="team">Equipo que la tiene (0 = el del usuario).</param>
        /// <param name="x">Metros hacia el arco rival, desde el medio.</param>
        /// <param name="y">Metros hacia un costado.</param>
        /// <returns>Vacío si se pudo.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceBall(int team, float x, float y)
        {
            if (!(Match(out _) is Football.Core.MatchCore.MatchEngine engine) || engine.Phase != Football.Core.MatchCore.MatchPhase.Playing) return "no hay juego en curso";
            var at = new Football.Core.Common.Vec2(engine.Teams[team].AttackDirection * x, y);
            Football.Core.MatchCore.MatchPlayer owner = engine.Teams[team].Players.Skip(1).OrderBy(p => Football.Core.Common.Vec2.Distance(engine.TestAnchor(p, true), at)).First();
            engine.TestPlaceBall(new Football.Core.Common.Vec3(at.X, at.Y, 0f), default, owner);
            foreach (Football.Core.MatchCore.MatchPlayer p in engine.Players) engine.TestPlace(p, p == owner ? at : p.IsKeeper ? engine.TestKeeperAnchor(p) : engine.TestAnchor(p, p.Team == team));
            engine.TestGiveBall(owner);
            return string.Empty;
        }

        /// <summary>Para las pruebas automáticas: se cobra ahora mismo un penal, un córner, una falta o un saque de arco para un equipo (D-270, D-271, D-276).</summary>
        /// <param name="kind">«penal», «corner», «falta» (cerca del área), «lejos» (en mitad de cancha), «arco» (saque de arco con los dos equipos todavía en el área) «manos» (el arquero la tiene en las manos y tres delanteros encima, D-284), «saque» (del medio, D-298) o «solo» (su delantero se va solo contra el arquero, D-300).</param>
        /// <param name="team">Equipo que lo saca (0 = el del usuario).</param>
        /// <returns>Vacío si se pudo.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceSetPiece(string kind, int team)
        {
            if (!(Match(out _) is Football.Core.MatchCore.MatchEngine engine) || engine.Phase != Football.Core.MatchCore.MatchPhase.Playing) return "no está en juego";
            float end = engine.Teams[team].AttackDirection;
            bool penalty = kind == "penal";
            if (kind == "falta" || kind == "lejos")
            {
                engine.TestStartSetPiece(Football.Core.MatchCore.RestartKind.FreeKick, team, new Football.Core.Common.Vec2(end * (kind == "falta" ? engine.Pitch.HalfLength - 25f : 4f), kind == "falta" ? 6f : -9f));
                return string.Empty;
            }

            if (kind == "amarilla" || kind == "roja" || kind == "doble")
            {
                // La tarjeta es para un jugador de ese equipo: entra tarde contra el que lleva la pelota.
                var fouler = engine.Teams[team].Players[3]; var victim = engine.Teams[1 - team].Players[9];
                engine.TestPlace(victim, new Football.Core.Common.Vec2(-end * 12f, 9f)); engine.TestPlace(fouler, new Football.Core.Common.Vec2(-end * 13f, 9.6f)); engine.TestGiveBall(victim);
                Football.Core.MatchCore.CardConfig cards = engine.Config.Cards; float red = cards.RedSlideBehind, yellow = cards.SlideBehind, advantage = engine.Config.Moves.AdvantageMinProgress;
                cards.RedSlideBehind = kind == "roja" ? 1f : 0f; cards.SlideBehind = 9f; cards.LastMan = false; engine.Config.Moves.AdvantageMinProgress = 2f;
                if (kind == "doble") fouler.Yellows = 1;
                engine.TestCommitFoul(fouler, victim, Football.Core.MatchCore.FoulKind.SlideBehind);
                cards.RedSlideBehind = red; cards.SlideBehind = yellow; cards.LastMan = true; engine.Config.Moves.AdvantageMinProgress = advantage;
                return string.Empty;
            }

            if (kind == "arco")
            {
                for (int i = 1; i < engine.Teams[0].Players.Length; i++)
                {
                    engine.TestPlace(engine.Teams[team].Players[i], new Football.Core.Common.Vec2(-end * (engine.Pitch.HalfLength - 5f - i % 4 * 2.5f), i * 2.6f - 14f));
                    engine.TestPlace(engine.Teams[1 - team].Players[i], new Football.Core.Common.Vec2(-end * (engine.Pitch.HalfLength - 6f - i % 5 * 2f), i * 2.4f - 12f));
                }

                engine.TestStartSetPiece(Football.Core.MatchCore.RestartKind.GoalKick, team, new Football.Core.Common.Vec2(-end * (engine.Pitch.HalfLength - 5.5f), 4f));
                return string.Empty;
            }

            if (kind == "saque")
            {
                engine.TestKickoff(team);
                return string.Empty;
            }

            if (kind == "solo")
            {
                float line = engine.Pitch.HalfLength;
                for (int i = 1; i < engine.Teams[0].Players.Length; i++)
                {
                    engine.TestPlace(engine.Teams[team].Players[i], new Football.Core.Common.Vec2(end * (line - 42f - i % 4 * 3f), i * 5f - 28f));
                    engine.TestPlace(engine.Teams[1 - team].Players[i], new Football.Core.Common.Vec2(end * (line - 44f - i % 4 * 3f), i * 5f - 26f));
                }

                engine.TestPlace(engine.Teams[1 - team].Players[0], new Football.Core.Common.Vec2(end * (line - 2.5f), 0f));
                Football.Core.MatchCore.MatchPlayer striker = engine.Teams[team].Players[engine.Teams[team].Players.Length - 1];
                engine.TestPlace(striker, new Football.Core.Common.Vec2(end * (line - 30f), 2f));
                striker.Heading = end > 0f ? 0f : Mathf.PI;
                engine.TestGiveBall(striker);
                return string.Empty;
            }

            if (kind == "manos")
            {
                Football.Core.MatchCore.MatchPlayer keeper = engine.Teams[team].Players[0];
                engine.TestPlace(keeper, new Football.Core.Common.Vec2(-end * (engine.Pitch.HalfLength - 6.5f), 0f));
                for (int i = 0; i < 3; i++) engine.TestPlace(engine.Teams[1 - team].Players[8 + i], new Football.Core.Common.Vec2(-end * (engine.Pitch.HalfLength - 8f), (i - 1) * 2f));
                engine.TestGiveBall(keeper);
                return string.Empty;
            }

            engine.TestStartSetPiece(penalty ? Football.Core.MatchCore.RestartKind.Penalty : Football.Core.MatchCore.RestartKind.Corner, team,
                penalty ? engine.Pitch.PenaltySpot(end) : new Football.Core.Common.Vec2(end * engine.Pitch.HalfLength, engine.Pitch.HalfWidth));
            return string.Empty;
        }

        /// <summary>Para las pruebas automáticas: el jugador del usuario queda solo frente al arco con la pelota, y el arquero corrido, para probar el tiro y la red (D-286, D-287).</summary>
        /// <param name="distance">Metros hasta el arco.</param>
        /// <returns>Vacío si se pudo.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceChance(float distance)
        {
            if (!(Match(out _) is Football.Core.MatchCore.MatchEngine engine) || engine.Phase != Football.Core.MatchCore.MatchPhase.Playing) return "no está en juego";
            float end = engine.Teams[0].AttackDirection, line = engine.Pitch.HalfLength;
            for (int i = 0; i < engine.Teams[1].Players.Length; i++) engine.TestPlace(engine.Teams[1].Players[i], new Football.Core.Common.Vec2(end * (i == 0 ? line - 1f : 0f), i == 0 ? 12f : i * 5f - 28f));
            for (int i = 1; i < engine.Teams[0].Players.Length; i++) engine.TestPlace(engine.Teams[0].Players[i], new Football.Core.Common.Vec2(-end * 6f, i * 5f - 28f));
            Football.Core.MatchCore.MatchPlayer striker = engine.Teams[0].Players[engine.Teams[0].Players.Length - 1];
            engine.TestPlace(striker, new Football.Core.Common.Vec2(end * (line - distance), 1f));
            striker.Heading = end > 0f ? 0f : Mathf.PI;
            engine.TestGiveBall(striker);
            engine.Teams[0].Controlled = striker;
            return string.Empty;
        }

        /// <summary>Para las pruebas automáticas: «fase toma amarillas-propias rojas-propias amarillas-rivales rojas-rivales».</summary>
#if BROWSER
        [JSExport]
#endif
        internal static string CardInfo()
        {
            if (!(Match(out _) is Football.Core.MatchCore.MatchEngine engine)) return string.Empty;
            Football.Core.Domain.TeamStats mine = engine.Teams[0].Stats, theirs = engine.Teams[1].Stats;
            return engine.Phase + (typeof(MatchScreen).GetField("_view", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(typeof(GameRoot).GetField("_match", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(s_root?.GetComponent<GameRoot>())) is MatchView view && view.CardScene ? " 1 " : " 0 ") + mine.Yellows + " " + mine.Reds + " " + theirs.Yellows + " " + theirs.Reds;
        }

        /// <summary>Para las pruebas automáticas: la pelota («x y altura velocidad fase adentro lado») medida hacia el arco que ataca el usuario: x = 0 es la línea de gol y positivo, adentro.</summary>
#if BROWSER
        [JSExport]
#endif
        internal static string BallInfo()
        {
            if (!(Match(out _) is Football.Core.MatchCore.MatchEngine engine)) return string.Empty;
            Football.Core.MatchCore.BallState ball = engine.Ball;
            float end = engine.Teams[0].AttackDirection;
            return FormattableString.Invariant($"{ball.Pos.X * end - engine.Pitch.HalfLength:F3} {ball.Pos.Y:F3} {ball.Pos.Z:F3} {ball.Vel.Length:F2} {engine.Phase} {(engine.BallInNet ? 1 : 0)} {end}");
        }

        /// <summary>Para las pruebas automáticas: el marcador, la fase y el penal o tiro libre en juego («goles goles fase escena mira …»); al final, la barra de precisión: si corre, la aguja, el medio del verde, su medio ancho y por cuánto se erró (D-309).</summary>
#if BROWSER
        [JSExport]
#endif
        internal static string MatchInfo()
        {
            if (!(Match(out _) is Football.Core.MatchCore.MatchEngine engine)) return string.Empty;
            return FormattableString.Invariant($"{engine.Teams[0].Stats.Goals} {engine.Teams[1].Stats.Goals} {engine.Phase} {(engine.PenaltyScene ? 1 : 0)} {(engine.PenaltyToTake(0) ? "patea" : engine.PenaltyToSave(0) ? "ataja" : engine.FreeKickToTake(0) ? "falta" : "-")} {(engine.PenaltyRunUp ? 1 : 0)} {(engine.ClearanceChance(0) ? 1 : 0)} {engine.Teams[0].Stats.Saves} {engine.Teams[1].Stats.Saves} {(engine.Precision.Visible ? 1 : 0)} {engine.Precision.Needle:F3} {engine.Precision.Spot:F3} {engine.Precision.Half:F3} {engine.Precision.Miss:F2}");
        }

        /// <summary>Para las pruebas automáticas: quién tiene la pelota («arquero», «otro» o «nadie»), quién la tocó por última vez (equipo) y a cuántos metros del arquero está el rival más cercano (D-284); después, dónde está el arquero, los segundos que le quedan, si la juega con el pie, si se lo puede hacer salir y qué lado defiende.</summary>
        /// <param name="team">Equipo del arquero.</param>
#if BROWSER
        [JSExport]
#endif
        internal static string KeeperInfo(int team)
        {
            if (!(Match(out _) is Football.Core.MatchCore.MatchEngine engine)) return string.Empty;
            Football.Core.MatchCore.MatchPlayer keeper = engine.Teams[team].Players[0];
            float nearest = 99f;
            foreach (Football.Core.MatchCore.MatchPlayer p in engine.Teams[1 - team].Players)
            {
                if (!p.SentOff && !p.IsKeeper) nearest = Mathf.Min(nearest, Football.Core.Common.Vec2.Distance(p.Pos, keeper.Pos));
            }

            return FormattableString.Invariant($"{(engine.Owner == keeper ? "arquero" : engine.Owner != null ? "otro" : "nadie")} {(engine.LastToucher != null ? engine.LastToucher.Team : -1)} {nearest:F1} {keeper.Pos.X:F2} {keeper.Pos.Y:F2} {engine.KeeperSecondsLeft(team):F2} {(keeper.FeetOnly ? 1 : 0)} {(engine.KeeperCanRush(team) ? 1 : 0)} {engine.Teams[team].DefendedEnd}");
        }

        /// <summary>Para las pruebas automáticas: dónde está el árbitro y dónde la pelota (X Y X Y) y a cuántos metros tiene al jugador más cercano (D-367). Vacío si no hay partido con árbitro.</summary>
#if BROWSER
        [JSExport]
#endif
        internal static string RefereeInfo()
        {
            const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance;
            object screen = typeof(GameRoot).GetField("_match", hidden)?.GetValue(s_root?.GetComponent<GameRoot>());
            object view = typeof(MatchScreen).GetField("_view", hidden)?.GetValue(screen);
            if (view == null || !(typeof(MatchView).GetField("_officials", hidden)?.GetValue(view) is MatchOfficials officials) || !(Match(out _) is Football.Core.MatchCore.MatchEngine engine)) return string.Empty;
            Vector2 at = officials.RefereeAt;
            float near = 99f;
            foreach (Football.Core.MatchCore.MatchPlayer p in engine.Players) near = p.SentOff ? near : Mathf.Min(near, Vector2.Distance(at, new Vector2(p.Pos.X, p.Pos.Y)));
            return FormattableString.Invariant($"{at.x:F2} {at.y:F2} {engine.Ball.Pos.X:F2} {engine.Ball.Pos.Y:F2} {near:F2}");
        }

        /// <summary>Para las pruebas automáticas: los dos equipos parados en sus puestos y un volante con la pelota en el medio, con un rival adelante (D-293). Vacío si se pudo.</summary>
        /// <param name="team">Equipo que tiene la pelota.</param>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceBuildUp(int team)
        {
            if (!(Match(out _) is Football.Core.MatchCore.MatchEngine engine) || engine.Phase != Football.Core.MatchCore.MatchPhase.Playing) return "no está en juego";
            float end = engine.Teams[team].AttackDirection;
            Football.Core.MatchCore.MatchPlayer[] mine = engine.Teams[team].Players, theirs = engine.Teams[1 - team].Players;
            Football.Core.MatchCore.MatchPlayer carrier = mine[mine.Length - 4];
            var at = new Football.Core.Common.Vec2(end * 6f, carrier.Pos.Y * 0.3f);
            engine.TestPlace(carrier, at);
            engine.TestGiveBall(carrier);
            for (int i = 0; i < mine.Length; i++)
            {
                if (mine[i] != carrier) engine.TestPlace(mine[i], engine.TestAnchor(mine[i], true));
                engine.TestPlace(theirs[i], engine.TestAnchor(theirs[i], false));
            }

            engine.TestPlace(theirs[theirs.Length - 4], at + new Football.Core.Common.Vec2(end * 4f, 0f));
            carrier.Heading = end > 0f ? 0f : Mathf.PI;
            engine.TestGiveBall(carrier);
            engine.Teams[team].Controlled = carrier;
            return string.Empty;
        }

        /// <summary>Para las pruebas automáticas: la pared en curso (D-293). «no» si no hay; si hay, quién tiene la pelota («recibe», «pica», «nadie», «otro»), si la persona maneja al que recibe, si el que pica quedó solo y su lugar respecto de la pelota.</summary>
#if BROWSER
        [JSExport]
#endif
        internal static string OneTwoInfo()
        {
            if (!(Match(out _) is Football.Core.MatchCore.MatchEngine engine)) return string.Empty;
            Football.Core.MatchCore.MatchPlayer runner = engine.OneTwoRunner, partner = engine.OneTwoPartner;
            if (runner == null) return "no " + (engine.Owner != null ? engine.Owner.Index : -1);
            string holds = engine.Owner == null ? "nadie" : engine.Owner == partner ? "recibe" : engine.Owner == runner ? "pica" : "otro";
            return FormattableString.Invariant($"{holds} {(partner != null && engine.Teams[runner.Team].Controlled == partner ? 1 : 0)} {(engine.OneTwoRunnerFree ? 1 : 0)} {runner.Index} {runner.Team} {runner.Pos.X:F1} {runner.Pos.Y:F1}");
        }

        /// <summary>Para las pruebas automáticas: el partido en curso termina con el usuario ganando por un gol y, si se dice, un título (D-234).</summary>
        /// <param name="title">Título que gana; vacío para que lo decida la partida (si era una final, es campeón).</param>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceTitle(string title)
        {
            if (!(Match(out MatchScreen screen) is Football.Core.MatchCore.MatchEngine engine)) return "sin partido";
            engine.Teams[0].Stats.Goals = engine.Teams[1].Stats.Goals + 1;
            if (title.Length > 0) screen.TitleWith = (own, other, shots, otherShots) => own > other ? title : null;
            return Finish(engine);
        }

        /// <summary>Para las pruebas automáticas: un equipo hace cambios en este momento, con un lateral, para ver su escena (D-250).</summary>
        /// <param name="team">Equipo (0 o 1).</param>
        /// <param name="count">Cuántos a la vez.</param>
        /// <returns>Los que entran, separados por comas; o por qué no se pudo, empezando con «no».</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceChange(int team, int count)
        {
            if (!(Match(out MatchScreen _) is Football.Core.MatchCore.MatchEngine engine)) return "no hay partido";
            if (engine.Phase != Football.Core.MatchCore.MatchPhase.Playing && !engine.InHalfTimeBreak) return "no está en juego";
            var names = new System.Collections.Generic.List<string>();
            Football.Core.MatchCore.TeamState t = engine.Teams[team];
            for (int b = 0; b < t.Bench.Length && names.Count < count; b++)
            {
                if (t.BenchUsed[b] || t.Bench[b].Role == Football.Core.Domain.Position.Goalkeeper) continue;
                Football.Core.MatchCore.SubstitutionResult r = engine.RequestSubstitution(team, t.Players[t.Players.Length - 1 - names.Count], b);
                if (r != Football.Core.MatchCore.SubstitutionResult.Accepted) return "no: " + r;
                names.Add(t.Bench[b].Name);
            }

            if (!engine.InHalfTimeBreak) engine.TestStartSetPiece(Football.Core.MatchCore.RestartKind.ThrowIn, team, new Football.Core.Common.Vec2(0f, engine.Pitch.HalfWidth));
            return string.Join(",", names);
        }

        /// <summary>Para las pruebas automáticas: termina el primer tiempo ahora mismo.</summary>
        /// <returns>Vacío, o por qué no se pudo.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceBreak()
        {
            if (!(Match(out MatchScreen _) is Football.Core.MatchCore.MatchEngine engine) || engine.Half != 1) return "no hay primer tiempo";
            engine.TestEndHalf();
            return string.Empty;
        }

        /// <summary>Para las pruebas automáticas: el partido, recién empezado, termina ya con estos goles, para ver su final (D-235).</summary>
        /// <param name="goals">Goles en orden, cada uno «equipo:parte:minuto», separados por comas.</param>
        /// <param name="knockout">Era una eliminatoria.</param>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceEnding(string goals, bool knockout)
        {
            if (!(Match(out MatchScreen screen) is Football.Core.MatchCore.MatchEngine engine)) return "sin partido";
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            foreach (string goal in goals.Split(',', System.StringSplitOptions.RemoveEmptyEntries))
            {
                string[] g = goal.Split(':');
                int team = int.Parse(g[0]);
                engine.Teams[team].Stats.Goals++;
                engine.Events.Add(new Football.Core.MatchCore.MatchEvent { Type = Football.Core.MatchCore.MatchEventType.Goal, Team = team, PlayerIndex = -1, Half = int.Parse(g[1]), Minute = int.Parse(g[2]) });
            }

            typeof(MatchScreen).GetField("_eventsSeen", hidden).SetValue(screen, engine.Events.Count); // no se festejan: ya pasaron
            typeof(MatchScreen).GetField("_knockout", hidden).SetValue(screen, knockout);
            return Finish(engine);
        }

        /// <summary>Para las pruebas automáticas: el club de la carrera recibe dinero, para poder empezar obras.</summary>
        /// <param name="millions">Millones de pesos que entran a la caja.</param>
        /// <returns>Vacío, o por qué no se pudo.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceCash(int millions)
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            Football.Core.Career.CareerSession session = (typeof(GameRoot).GetField("_career", hidden)?.GetValue(s_root?.GetComponent<GameRoot>()) as CareerController)?.Session;
            if (session == null) return "no hay carrera";
            session.Data.Finances[session.Data.UserClubId].Cash += millions * 1_000_000L;
            return string.Empty;
        }

        /// <summary>Para las pruebas automáticas: la directiva no despide al técnico, así una prueba de varios meses no depende de los resultados.</summary>
        /// <returns>Vacío, o por qué no se pudo.</returns>
#if BROWSER
        [JSExport]
#endif
        internal static string ForceJob()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            Football.Core.Career.CareerSession session = (typeof(GameRoot).GetField("_career", hidden)?.GetValue(s_root?.GetComponent<GameRoot>()) as CareerController)?.Session;
            if (session == null || !(typeof(Football.Core.Career.CareerSession).GetField("_cfg", hidden)?.GetValue(session) is Football.Core.Career.CareerConfigs configs)) return "no hay carrera";
            configs.Career.Board.FireThreshold = 0f;
            return string.Empty;
        }

        private static Football.Core.MatchCore.MatchEngine Match(out MatchScreen screen)
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            screen = typeof(GameRoot).GetField("_match", hidden)?.GetValue(s_root?.GetComponent<GameRoot>()) as MatchScreen;
            return screen == null ? null : typeof(MatchScreen).GetField("_engine", hidden)?.GetValue(screen) as Football.Core.MatchCore.MatchEngine;
        }

        private static string Finish(Football.Core.MatchCore.MatchEngine engine)
        {
            engine.Events.Add(new Football.Core.MatchCore.MatchEvent { Type = Football.Core.MatchCore.MatchEventType.FullTime, Team = -1, PlayerIndex = -1, Half = engine.Half, Minute = (int)engine.Minute }); // el pitazo
            typeof(Football.Core.MatchCore.MatchEngine).GetProperty("Phase")?.SetValue(engine, Football.Core.MatchCore.MatchPhase.Finished);
            return string.Empty;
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

        /// <summary>Medidas de todo lo que se ve (ver <see cref="UiPainter.Boxes"/>), para la revisión automática de las pantallas.</summary>
#if BROWSER
        [JSExport]
#endif
        internal static string Boxes()
        {
            s_ui.Boxes = new System.Text.StringBuilder();
            s_ui.Paint();
            string all = s_ui.Boxes.ToString();
            s_ui.Boxes = null;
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
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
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
            Vector3 place = Vector3.zero;
            Quaternion turn = Quaternion.identity;
            Camera close = s_closeField > 0f ? Camera.main : null;
            float field = 0f;
            if (close != null)
            {
                place = close.transform.position; turn = close.transform.rotation; field = close.fieldOfView;
                close.transform.position = s_closeEye; close.transform.LookAt(s_closeAt); close.fieldOfView = s_closeField;
                NearDetail(); // la cámara del juego sigue lejos: sin esto, el primer plano muestra la malla liviana
            }

            if (s_eye.HasValue && Camera.main != null) { Camera.main.transform.position = s_eye.Value; Camera.main.transform.LookAt(s_target); }
            s_scene.Paint();
            if (close != null) { close.transform.position = place; close.transform.rotation = turn; close.fieldOfView = field; }
            s_ui.Paint();
            Present();
            FrameTimingManager.Cpu = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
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
