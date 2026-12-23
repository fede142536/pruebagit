using System.Collections.Generic;
using Football.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Opciones del menú principal.</summary>
    public enum MainMenuChoice
    {
        /// <summary>Nada elegido todavía.</summary>
        None,
        /// <summary>Partido amistoso.</summary>
        Friendly,
        /// <summary>3 contra 3 en cancha cerrada.</summary>
        Indoor,
        /// <summary>Ajustes.</summary>
        Settings,
        /// <summary>Modo carrera.</summary>
        Career,
        /// <summary>Torneo.</summary>
        Tournament,
        /// <summary>Prueba de rendimiento.</summary>
        Benchmark,
        /// <summary>Galería de calidad (jugadores, escudos, camisetas, estadios y más).</summary>
        Gallery,
        /// <summary>Entrenamiento en la cancha cerrada.</summary>
        Practice
    }

    /// <summary>
    /// Menú principal (diseño «Noche + verde cancha» con baldosas, como los menús de los juegos de fútbol de consola): una cuadrícula de baldosas con el título,
    /// una descripción corta y qué hace al entrar. Tocar una baldosa la abre.
    /// </summary>
    public sealed class MainMenuScreen : MenuScreenBase
    {
        private struct Entry
        {
            public string Key; // prefijo de los textos en Data/locale/ui.*.json
            public MainMenuChoice Choice;
            public bool Available;
            public TileIconKind Icon;
        }

        private static readonly Entry[] Entries =
        {
            new Entry { Key = "menu.friendly", Icon = TileIconKind.Ball, Choice = MainMenuChoice.Friendly, Available = true },
            new Entry { Key = "menu.potrero", Icon = TileIconKind.Goal, Choice = MainMenuChoice.Indoor, Available = true },
            new Entry { Key = "menu.career", Icon = TileIconKind.Trophy, Choice = MainMenuChoice.Career, Available = true },
            new Entry { Key = "menu.tournament", Icon = TileIconKind.Bracket, Choice = MainMenuChoice.Tournament, Available = true },
            new Entry { Key = "menu.practice", Icon = TileIconKind.Pitch, Choice = MainMenuChoice.Practice, Available = true },
            new Entry { Key = "menu.settings", Icon = TileIconKind.Gear, Choice = MainMenuChoice.Settings, Available = true },
            new Entry { Key = "menu.benchmark", Icon = TileIconKind.Gauge, Choice = MainMenuChoice.Benchmark, Available = true },
            new Entry { Key = "menu.gallery", Icon = TileIconKind.Frame, Choice = MainMenuChoice.Gallery, Available = true }
        };

        // Paleta «Mosaico de colores»: fondo gris oscuro y un color propio por modo (UiTheme.Mosaic).
        private static readonly Color Bg = new Color(0.086f, 0.094f, 0.122f);
        private static readonly Color Accent = new Color(1f, 1f, 1f);
        private static readonly Color AccentStrong = new Color(0.961f, 0.965f, 0.980f);
        private static readonly Color Dim = new Color(0.745f, 0.765f, 0.824f);

        private const float MarginX = 90f, GridTop = 800f, TileWidth = 410f, TileHeight = 300f, TileGap = 16f;
        private const int Columns = 4;
        private readonly TileGrid _grid;
        private readonly Text _error;
        private readonly Text _quitHint;
        private float _quitUntil = -1f;
        private const float QuitConfirmSeconds = 2.5f;

        /// <summary>Opción elegida en este fotograma.</summary>
        public MainMenuChoice Choice { get; private set; }

        /// <summary>Crea el menú.</summary>
        public MainMenuScreen(Transform parent, PointerInput pointers) : base(parent, pointers, "MenuPrincipalUI")
        {
            UiKit.Panel(Root, "FondoNoche", new Vector2(960f, 540f), UiKit.FullScreenSize, Bg); // cubre toda la pantalla, sea cual sea la proporción
            DrawPitch();

            UiKit.Label(Root, "Logo", new Vector2(MarginX + 350f, 960f), new Vector2(700f, 100f), Locale.Get("app.title"), 84, AccentStrong, TextAnchor.MiddleLeft);
            UiKit.Label(Root, "Lema", new Vector2(MarginX + 380f, 890f), new Vector2(760f, 36f), Locale.Get("app.tagline"), 22, Dim, TextAnchor.MiddleLeft);
            UiKit.Label(Root, "Migas", new Vector2(1920f - MarginX - 300f, 960f), new Vector2(600f, 40f), Locale.Get("menu.crumb"), 24, Dim, TextAnchor.MiddleRight);

            float gridWidth = Columns * TileWidth + (Columns - 1) * TileGap;
            _grid = new TileGrid(Root, "Menu", Entries.Length, Columns, new Vector2(960f - gridWidth * 0.5f, GridTop), new Vector2(TileWidth, TileHeight), TileGap);
            var tiles = new List<TileSpec>(Entries.Length);
            int index = 0;
            foreach (Entry e in Entries)
            {
                bool play = e.Choice == MainMenuChoice.Friendly || e.Choice == MainMenuChoice.Indoor || e.Choice == MainMenuChoice.Tournament;
                tiles.Add(new TileSpec
                {
                    Title = Locale.Get(e.Key),
                    Subtitle = Locale.Get(e.Key + ".desc"),
                    Badge = Locale.Get(e.Available ? (play ? "menu.play" : "menu.enter") : "menu.soon"),
                    Icon = e.Icon,
                    Enabled = e.Available,
                    Tint = UiTheme.MosaicColor(index++)
                });
            }

            _grid.SetTiles(tiles);
            UiKit.Label(Root, "Version", new Vector2(960f, 40f), new Vector2(1800f, 40f), Locale.Get("app.version"), 22, Dim);
            _error = UiKit.Label(Root, "Error", new Vector2(960f, 130f), new Vector2(1200f, 60f), string.Empty, 24, UiTheme.Warning);
            _quitHint = UiKit.Label(Root, "Salir", new Vector2(960f, 85f), new Vector2(1200f, 40f), Locale.Get("menu.quit.confirm"), 24, AccentStrong);
            _quitHint.gameObject.SetActive(false);
        }

        /// <summary>
        /// Pedido de salir del juego (atrás, Esc, ○): la primera vez muestra un aviso; solo una segunda pulsación dentro de unos segundos confirma.
        /// Así una pulsación por costumbre para «volver» no cierra el juego.
        /// </summary>
        /// <returns>true si hay que salir.</returns>
        public bool ConfirmQuit()
        {
            if (Time.unscaledTime <= _quitUntil)
            {
                return true;
            }

            _quitUntil = Time.unscaledTime + QuitConfirmSeconds;
            _quitHint.gameObject.SetActive(true);
            return false;
        }

        /// <summary>Dibuja las líneas de una cancha, tenues, de fondo (marco, línea media y áreas).</summary>
        private void DrawPitch()
        {
            var c = new Color(Accent.r, Accent.g, Accent.b, 0.07f);
            void Rect(string name, float cx, float cy, float w, float h)
            {
                const float t = 3f;
                UiKit.Panel(Root, name + "N", new Vector2(cx, cy + h / 2f), new Vector2(w, t), c);
                UiKit.Panel(Root, name + "S", new Vector2(cx, cy - h / 2f), new Vector2(w, t), c);
                UiKit.Panel(Root, name + "O", new Vector2(cx - w / 2f, cy), new Vector2(t, h), c);
                UiKit.Panel(Root, name + "E", new Vector2(cx + w / 2f, cy), new Vector2(t, h), c);
            }

            Rect("Cancha", 960f, 540f, 1920f - 2f * 40f, 1080f - 2f * 40f);
            UiKit.Panel(Root, "LineaMedia", new Vector2(960f, 540f), new Vector2(3f, 1080f - 2f * 40f), c);
            UiKit.Panel(Root, "Circulo", new Vector2(960f, 540f), new Vector2(260f, 260f), c, true);
            UiKit.Panel(Root, "CirculoCentro", new Vector2(960f, 540f), new Vector2(254f, 254f), Bg, true);
        }

        /// <summary>Ya no se muestran los clubes de la portada en el menú (se quitó «TU CLUB»); se conserva para no cambiar a quien la llama.</summary>
        /// <param name="clubs">Índices de <see cref="TeamCatalog.Teams"/> (se ignoran).</param>
        public void ShowClubs(int[] clubs)
        {
        }

        /// <summary>Muestra un aviso de error bajo las baldosas (null para quitarlo).</summary>
        public void SetError(string message)
        {
            _error.text = message ?? string.Empty;
        }

        /// <inheritdoc />
        public override void Show()
        {
            Choice = MainMenuChoice.None;
            base.Show();
        }

        /// <summary>Procesa los toques del fotograma: tocar una baldosa la resalta y la abre.</summary>
        public void Update()
        {
            if (_quitHint.gameObject.activeSelf && Time.unscaledTime > _quitUntil)
            {
                _quitHint.gameObject.SetActive(false);
            }

            Choice = MainMenuChoice.None;
            int count = Taps(out Vector2[] taps);
            for (int t = 0; t < count; t++)
            {
                int hit = _grid.Hit(taps[t]);
                if (hit < 0)
                {
                    continue;
                }

                _grid.Select(hit);
                if (_grid.IsEnabled(hit))
                {
                    Choice = Entries[hit].Choice;
                }
            }
        }
    }
}
