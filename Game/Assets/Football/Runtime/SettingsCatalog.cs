using System;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Sección de los ajustes.</summary>
    public enum SettingCategory
    {
        /// <summary>Gráficos y rendimiento.</summary>
        Graphics,
        /// <summary>Audio.</summary>
        Audio,
        /// <summary>Controles.</summary>
        Controls,
        /// <summary>Reglas del partido.</summary>
        Rules,
        /// <summary>Cámara del partido (en juego se cambia con su propio panel).</summary>
        Camera
    }

    /// <summary>Un ajuste: texto a mostrar, cómo pasa al siguiente valor, sección y si se puede cambiar durante el partido.</summary>
    public sealed class SettingItem
    {
        /// <summary>Sección.</summary>
        public SettingCategory Category;
        /// <summary>Se puede cambiar en la pausa sin salir del partido.</summary>
        public bool Live;
        /// <summary>Texto con el valor actual.</summary>
        public Func<GameSettings, string> Text;
        /// <summary>Pasa al siguiente valor.</summary>
        public Action<GameSettings> Next;
        /// <summary>Solo tiene sentido en el ordenador (pantalla completa, botones en pantalla): en el celular no se muestra.</summary>
        public bool DesktopOnly;
    }

    /// <summary>
    /// Catálogo único de ajustes. El menú principal muestra todos por secciones; la pausa del partido, solo los que se pueden
    /// cambiar en vivo (audio, controles táctiles y calidad gráfica); las reglas del partido quedan bloqueadas.
    /// Los delegados se crean una sola vez al arrancar.
    /// </summary>
    public static class SettingsCatalog
    {
        /// <summary>Nombres de las secciones.</summary>
        public static string[] CategoryLabels => _CategoryLabels ?? (_CategoryLabels = Locale.Many("lbl.category", 5));
        private static string[] _CategoryLabels;

        /// <summary>Todos los ajustes.</summary>
        public static readonly SettingItem[] Items =
        {
            Item(SettingCategory.Graphics, true, s => Locale.Get("set.quality") + ": " + GameSettings.QualityLabels[s.Quality],
                s => s.Quality = (s.Quality + 1) % GameSettings.QualityLabels.Length),
            Item(SettingCategory.Graphics, true, s => Locale.Get("set.resolution") + ": " + GameSettings.ResolutionLabels[s.Resolution],
                s => s.Resolution = (s.Resolution + 1) % GameSettings.ResolutionLabels.Length),
            Item(SettingCategory.Graphics, true, s => Locale.Get("set.fps") + ": " + s.TargetFps, s => s.TargetFps = s.TargetFps == 30 ? 60 : 30),
            Item(SettingCategory.Graphics, false, s => Locale.Get("set.autoquality") + ": " + YesNo(s.AutoQuality), s => s.AutoQuality = !s.AutoQuality),
            Item(SettingCategory.Graphics, false, s => Locale.Get("set.realheads") + ": " + YesNo(s.RealHeads), s => s.RealHeads = !s.RealHeads),
            Item(SettingCategory.Graphics, false, s => Locale.Get("set.fullscreen") + ": " + YesNo(s.Fullscreen), s => s.Fullscreen = !s.Fullscreen, true),
            Item(SettingCategory.Graphics, false, s => Locale.Get("settings.intro") + ": " + YesNo(s.TeamIntro), s => s.TeamIntro = !s.TeamIntro),
            Item(SettingCategory.Graphics, false, s => Locale.Get("set.debug") + ": " + YesNo(s.ShowDebug), s => s.ShowDebug = !s.ShowDebug),

            Item(SettingCategory.Audio, true, s => Locale.Get("set.master") + ": " + GameSettings.VolumeLabels[s.MasterVolume], s => s.MasterVolume = (s.MasterVolume + 1) % 5),
            Item(SettingCategory.Audio, true, s => Locale.Get("set.stadium") + ": " + GameSettings.VolumeLabels[s.StadiumVolume], s => s.StadiumVolume = (s.StadiumVolume + 1) % 5),
            Item(SettingCategory.Audio, true, s => Locale.Get("set.music") + ": " + GameSettings.VolumeLabels[s.MusicVolume], s => s.MusicVolume = (s.MusicVolume + 1) % 5),
            Item(SettingCategory.Audio, false, s => Locale.Get("music.all") + ": " + MenuMusic.OnCount(s.MenuSongs) + " / " + MenuMusic.Count,
                s => s.MenuSongs = MenuMusic.ToggleAll(s.MenuSongs)),
            Song(0), Song(1), Song(2), Song(3), Song(4), Song(5), Song(6),
            Item(SettingCategory.Audio, true, s => Locale.Get("set.effects") + ": " + GameSettings.VolumeLabels[s.EffectsVolume], s => s.EffectsVolume = (s.EffectsVolume + 1) % 5),
            ShoutItem(0, "set.shout.up"), ShoutItem(1, "set.shout.down"), ShoutItem(2, "set.shout.left"), ShoutItem(3, "set.shout.right"),
            Item(SettingCategory.Audio, true, s => Locale.Get("set.vibration") + ": " + YesNo(s.Vibration), s => s.Vibration = !s.Vibration),

            Item(SettingCategory.Controls, false, s => Locale.Get("set.screenbuttons") + ": " + YesNo(s.ScreenButtons), s => s.ScreenButtons = !s.ScreenButtons, true),
            // No van en los ajustes rápidos de la pausa: la cámara tiene su propio botón y su panel (CameraPanel).
            Item(SettingCategory.Camera, false, s => Locale.Get("set.camera") + ": " + GameSettings.CameraLabel(s.CameraMode), s => s.CameraMode = (s.CameraMode + 1) % GameSettings.CameraLabelKeys.Length),
            Item(SettingCategory.Camera, false, s => Locale.Get("cam.distance") + ": " + GameSettings.CameraDistanceLabel(s.CameraDistance), s => s.CameraDistance = (s.CameraDistance + 1) % GameSettings.CameraDistances.Length),
            Item(SettingCategory.Controls, true, s => Locale.Get("set.joystick") + ": " + Locale.Get(s.FixedJoystick ? "lbl.fixed" : "lbl.floating"), s => s.FixedJoystick = !s.FixedJoystick),
            Item(SettingCategory.Controls, true, s => Locale.Get("set.deadzone") + ": " + GameSettings.DeadZoneLabels[s.DeadZone],
                s => s.DeadZone = (s.DeadZone + 1) % GameSettings.DeadZoneLabels.Length),
            Item(SettingCategory.Controls, true, s => Locale.Get("set.buttonsize") + ": " + Locale.Get(s.BigButtons ? "lbl.big" : "lbl.normal"), s => s.BigButtons = !s.BigButtons),
            Item(SettingCategory.Controls, true, s => Locale.Get("set.opacity") + ": " + GameSettings.OpacityLabels[s.ButtonOpacity], s => s.ButtonOpacity = (s.ButtonOpacity + 1) % 3),
            Item(SettingCategory.Controls, true, s => Locale.Get("set.assist") + ": " + GameSettings.AssistLabels[s.PassAssist], s => s.PassAssist = (s.PassAssist + 1) % 4),
            Item(SettingCategory.Controls, true, s => Locale.Get("set.lefty") + ": " + YesNo(s.LeftHanded), s => s.LeftHanded = !s.LeftHanded),
            Item(SettingCategory.Controls, true, s => Locale.Get("set.through") + ": " + YesNo(s.ShowThrough), s => s.ShowThrough = !s.ShowThrough),
            Item(SettingCategory.Controls, true, s => Locale.Get("set.moves") + ": " + YesNo(s.ShowMoves), s => s.ShowMoves = !s.ShowMoves),
            Item(SettingCategory.Controls, true, s => Locale.Get("set.cross") + ": " + YesNo(s.ShowCross), s => s.ShowCross = !s.ShowCross),
            Item(SettingCategory.Controls, true, s => Locale.Get("set.names") + ": " + MatchSetupScreen.NameModeLabel(s.Names), s => s.Names = (NameMode)(((int)s.Names + 1) % 3)),

            Item(SettingCategory.Rules, false, s => Locale.Get("set.minutes") + ": " + TeamCatalog.HalfMinutes[s.Length], s => s.Length = (s.Length + 1) % TeamCatalog.HalfMinutes.Length),
            Item(SettingCategory.Rules, false, s => Locale.Get("set.difficulty") + ": " + TeamCatalog.DifficultyLabels[s.Difficulty].ToUpperInvariant(),
                s => s.Difficulty = (s.Difficulty + 1) % TeamCatalog.DifficultyLabels.Length),
            Item(SettingCategory.Rules, false, s => Locale.Get("set.speed") + ": " + GameSettings.SpeedLabels[s.Speed], s => s.Speed = (s.Speed + 1) % GameSettings.Speeds.Length)
        };

        private static SettingItem Item(SettingCategory c, bool live, Func<GameSettings, string> text, Action<GameSettings> next, bool desktopOnly = false) =>
            new SettingItem { Category = c, Live = live, Text = text, Next = next, DesktopOnly = desktopOnly };

        /// <summary>Una de las cuatro órdenes del DT que se dan en vivo con la cruceta: cada toque pasa a la siguiente orden (o a ninguna).</summary>
        private static SettingItem ShoutItem(int slot, string labelKey) =>
            Item(SettingCategory.Controls, true, s => Locale.Get(labelKey) + ": " + Locale.Get("mx.shout." + s.ShoutSlots[slot]),
                s => s.ShoutSlots[slot] = (s.ShoutSlots[slot] + 1) % GameSettings.ShoutKinds);

        /// <summary>Encender o apagar una canción de los menús (no se puede cambiar en el partido: ahí la música no suena).</summary>
        private static SettingItem Song(int index) =>
            Item(SettingCategory.Audio, false, s => Locale.Get("music." + index) + ": " + YesNo(MenuMusic.IsOn(s.MenuSongs, index)),
                s => s.MenuSongs = MenuMusic.Toggle(s.MenuSongs, index));

        private static string YesNo(bool v) => Locale.Get(v ? "lbl.yes" : "lbl.no");

        /// <summary>Pantalla completa o ventana en el ordenador (en el celular y en el editor no hace nada).</summary>
        /// <param name="s">Ajustes.</param>
        public static void ApplyWindow(GameSettings s)
        {
            if (Application.isMobilePlatform || Application.isEditor)
            {
                return;
            }

            FullScreenMode mode = s.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (Screen.fullScreenMode != mode)
            {
                Screen.fullScreenMode = mode;
            }
        }

        /// <summary>Aplica lo que tiene efecto inmediato fuera del partido (FPS, calidad, volumen general).</summary>
        public static void Apply(GameSettings s)
        {
            Application.targetFrameRate = s.TargetFps;
            ApplyWindow(s);
            GraphicsQuality.Apply(s.Quality, s.Resolution);
            Materials.SetRim(s.Quality > 0); // en calidad BAJA, jugadores sin luz de borde
            Materials.SetLighting(s.Quality > 0); // ni volumen de luz direccional
            Materials.SetPlanarShadows(s.Quality > 0 && GraphicsQuality.LoadStep < GraphicsQuality.ShadowOffStep); // la sombra proyectada es de calidad MEDIA y ALTA (y se apaga si el regulador baja mucho la carga); en BAJA queda el disco de contacto
            AudioListener.volume = GameSettings.Volume(s.MasterVolume);
            UseImportedHeads((s.RealHeads || s.Quality >= GraphicsQuality.PcLevel) && s.Quality > 0); // el perfil PC siempre usa las cabezas reales
            UseImportedBody(s.Quality > 0); // el cuerpo humano importado es de calidad MEDIA y ALTA; en BAJA se arma el procedural, más liviano
        }

        /// <summary>Cambia entre el cuerpo importado (calidad media y alta) y el procedural (calidad baja); lo usa la galería de calidad para compararlos.</summary>
        /// <param name="on">Verdadero para el cuerpo importado.</param>
        public static void SetImportedBody(bool on)
        {
            UseImportedBody(on);
        }

        private static readonly string[] HeadResources = { "Heads/head_a", "Heads/head_b", "Heads/head_c" };
        private static bool _headsLoaded;

        /// <summary>Enciende o apaga las cabezas importadas (se usan en los partidos que empiecen después). Si faltan los archivos, queda la procedural.</summary>
        private static void UseImportedHeads(bool on)
        {
            if (on && !_headsLoaded)
            {
                _headsLoaded = true;
                var files = new byte[HeadResources.Length][];
                for (int i = 0; i < files.Length; i++)
                {
                    TextAsset asset = Resources.Load<TextAsset>(HeadResources[i]);
                    files[i] = asset != null ? asset.bytes : null;
                }

                ImportedHead.Install(files);
                if (ImportedHead.Installed.Length == 0)
                {
                    Debug.LogWarning("Football: no se pudo leer ninguna cabeza de Resources/Heads; los jugadores usan la cabeza procedural.");
                }
            }

            SkinnedBodyGeometry.UseImportedHeads = on && ImportedHead.Installed.Length > 0;
            if (SkinnedBodyGeometry.UseImportedHeads)
            {
                var landmarks = new float[ImportedHead.BaseCount][]; // una cara pintada por cabeza base; las formas derivadas comparten la de su base
                for (int i = 0; i < landmarks.Length; i++)
                {
                    landmarks[i] = SkinnedBodyGeometry.FaceLandmarksOf(ImportedHead.Installed[i]);
                }

                FaceAtlas.Configure(landmarks); // la textura de cara pasa a las de las cabezas importadas
            }
            else
            {
                FaceAtlas.Configure(null);
            }
        }

        private const string HumanoidResource = "Humanoid/body";
        private static byte[] _humanoidBytes;
        private static bool _humanoidLoaded;

        /// <summary>Instala o retira el cuerpo importado (se usa en los partidos que empiecen después). Si el archivo falta, queda el procedural.</summary>
        private static void UseImportedBody(bool on)
        {
            if (!_humanoidLoaded)
            {
                _humanoidLoaded = true;
                TextAsset asset = Resources.Load<TextAsset>(HumanoidResource);
                _humanoidBytes = asset != null ? asset.bytes : null;
                if (_humanoidBytes == null)
                {
                    Debug.LogWarning("Football: no se encontró Resources/" + HumanoidResource + ".bytes; los jugadores usan el cuerpo procedural.");
                }
            }

            if (!HumanoidBody.Install(on ? _humanoidBytes : null) && on && _humanoidBytes != null)
            {
                Debug.LogWarning("Football: el archivo del cuerpo importado no se pudo leer; los jugadores usan el cuerpo procedural.");
            }
        }
    }
}
