using Football.Core.Data;
using UnityEngine;
using UnityEngine.UI;
using Football.Core.Domain;

namespace Football.Game
{
    /// <summary>Colores y piezas visuales comunes de los menús (tema «Mosaico de colores»: fondo gris oscuro neutro, acento azul y un color propio por modo y sección).</summary>
    public static class UiTheme
    {
        /// <summary>Color de acento.</summary>
        public static readonly Color Accent = new Color(0.235f, 0.588f, 1.000f);
        /// <summary>Acento oscuro (botón principal).</summary>
        public static readonly Color AccentDark = new Color(0.149f, 0.408f, 0.784f);
        /// <summary>Texto principal.</summary>
        public static readonly Color Text = new Color(0.961f, 0.965f, 0.980f);
        /// <summary>Texto secundario.</summary>
        public static readonly Color TextDim = new Color(0.745f, 0.765f, 0.824f);
        /// <summary>Texto apagado (opciones no disponibles).</summary>
        public static readonly Color TextMuted = new Color(0.451f, 0.471f, 0.549f);
        /// <summary>Panel translúcido.</summary>
        public static readonly Color Panel = new Color(0.118f, 0.125f, 0.165f, 0.9f);
        /// <summary>Botón normal.</summary>
        public static readonly Color Button = new Color(0.165f, 0.176f, 0.227f, 0.95f);
        /// <summary>Elemento seleccionado.</summary>
        public static readonly Color Selected = new Color(0.220f, 0.235f, 0.314f, 0.97f);
        /// <summary>Texto sobre los botones de acento (verde claro): casi negro, como en el diseño.</summary>
        public static readonly Color OnAccent = new Color(0.039f, 0.055f, 0.094f);
        /// <summary>Borde de los elementos inactivos (líneas del diseño).</summary>
        public static readonly Color Line = new Color(0.243f, 0.259f, 0.322f);
        /// <summary>Acento claro para elementos activos y títulos.</summary>
        public static readonly Color AccentStrong = new Color(0.667f, 0.824f, 1.000f);
        /// <summary>Ámbar del manual: alerta, prioridad alta o media, contrato por vencer.</summary>
        public static readonly Color Amber = new Color(0.878f, 0.69f, 0.29f);
        /// <summary>Peligro (salir, descartar).</summary>
        public static readonly Color Danger = new Color(0.878f, 0.408f, 0.353f);
        /// <summary>Aviso.</summary>
        public static readonly Color Warning = new Color(1f, 0.62f, 0.3f);
        /// <summary>Estrella encendida.</summary>
        public static readonly Color Gold = new Color(1f, 0.82f, 0.25f);

        /// <summary>Verde claro de los títulos pequeños y los encabezados de tabla.</summary>
        public static readonly Color AccentText = new Color(0.510f, 0.725f, 1.000f);

        /// <summary>Texto de cuerpo (#c2d3c9): descripciones y párrafos.</summary>
        public static readonly Color Body = new Color(0.855f, 0.867f, 0.906f);
        /// <summary>Verde claro de la prioridad BAJA (#71dcaa).</summary>
        public static readonly Color PriorityLow = new Color(0.443f, 0.863f, 0.667f);

        /// <summary>Colores de cada modo del menú principal y de las pestañas de la carrera (el «mosaico»): cada uno tiene el suyo.</summary>
        public static readonly Color[] Mosaic =
        {
            new Color(0.298f, 0.784f, 0.471f), // verde: amistoso
            new Color(0.235f, 0.588f, 1f),     // azul: potrero
            new Color(1f, 0.667f, 0.157f),     // naranja: carrera
            new Color(1f, 0.353f, 0.471f),     // rosa: torneo
            new Color(0.667f, 0.431f, 1f),     // violeta: ajustes
            new Color(0.157f, 0.784f, 0.824f), // cian: benchmark
            new Color(0.941f, 0.863f, 0.275f)  // amarillo: galería
        };

        /// <summary>Color del mosaico para un índice (da la vuelta si se pasa).</summary>
        /// <param name="index">Posición.</param>
        public static Color MosaicColor(int index) => Mosaic[((index % Mosaic.Length) + Mosaic.Length) % Mosaic.Length];

        private const float FrameBorder = 2f, CornerSize = 10f;

        /// <summary>
        /// Panel «plano técnico» del diseño: fondo translúcido, borde fino y una marca en cada esquina. Devuelve la imagen de relleno (se usa como cualquier panel).
        /// </summary>
        /// <param name="parent">Padre.</param>
        /// <param name="name">Nombre.</param>
        /// <param name="center">Centro.</param>
        /// <param name="size">Tamaño.</param>
        public static Image Frame(Transform parent, string name, Vector2 center, Vector2 size)
        {
            UiKit.Panel(parent, name + "Borde", center, size, Line);
            Image fill = UiKit.Panel(parent, name, center, size - new Vector2(2f * FrameBorder, 2f * FrameBorder), Panel);
            Vector2 half = size * 0.5f;
            var mark = new Color(AccentText.r, AccentText.g, AccentText.b, 0.85f);
            for (int i = 0; i < 4; i++)
            {
                // Marca «+» en cada esquina, como en el manual de diseño.
                var corner = center + new Vector2(i % 2 == 0 ? -half.x : half.x, i < 2 ? half.y : -half.y);
                UiKit.Panel(parent, name + "MarcaH" + i, corner, new Vector2(CornerSize * 1.6f, 2f), mark);
                UiKit.Panel(parent, name + "MarcaV" + i, corner, new Vector2(2f, CornerSize * 1.6f), mark);
            }

            return fill;
        }

        /// <summary>Borde de un panel creado con <see cref="Frame"/> (para cambiarle el color, por ejemplo al elegirlo).</summary>
        /// <param name="fill">Imagen devuelta por <see cref="Frame"/>.</param>
        public static Image FrameEdge(Image fill) => fill.transform.parent.Find(fill.name + "Borde").GetComponent<Image>();

        private static Sprite _gradient;
        private const float BackgroundAlpha = 1f; // opaco: no se transparentan las figuras 3D de la portada

        /// <summary>Fondo a pantalla completa con degradado vertical.</summary>
        public static void Background(Transform parent)
        {
            // Opaco: detrás no debe verse la portada 3D (TitleStage); el menú principal tiene su propio fondo.
            Image image = UiKit.Panel(parent, "Fondo", UiKit.Reference * 0.5f, UiKit.FullScreenSize, new Color(1f, 1f, 1f, BackgroundAlpha));
            image.sprite = Gradient();
            // Líneas de cancha muy tenues como decoración (marco, línea media, círculo y áreas), como en el diseño.
            Color line = new Color(1f, 1f, 1f, 0.05f);
            const float t = 3f, inset = 40f;
            float w = UiKit.Reference.x - 2f * inset, h = UiKit.Reference.y - 2f * inset;
            var centre = UiKit.Reference * 0.5f;
            UiKit.Panel(parent, "MarcoN", centre + new Vector2(0f, h / 2f), new Vector2(w, t), line);
            UiKit.Panel(parent, "MarcoS", centre - new Vector2(0f, h / 2f), new Vector2(w, t), line);
            UiKit.Panel(parent, "MarcoO", centre - new Vector2(w / 2f, 0f), new Vector2(t, h), line);
            UiKit.Panel(parent, "MarcoE", centre + new Vector2(w / 2f, 0f), new Vector2(t, h), line);
            UiKit.Panel(parent, "LineaCentral", centre, new Vector2(t, h), line);
            UiKit.Panel(parent, "Circulo", centre, new Vector2(300f, 300f), line, true);
            UiKit.Panel(parent, "CirculoInterior", centre, new Vector2(294f, 294f), new Color(0.075f, 0.082f, 0.105f, 0.95f), true);
        }

        private static Sprite Gradient()
        {
            if (_gradient != null)
            {
                return _gradient;
            }

            const int height = 64;
            var texture = new Texture2D(2, height, TextureFormat.RGBA32, false);
            var top = new Color(0.102f, 0.110f, 0.141f);
            var bottom = new Color(0.055f, 0.059f, 0.078f);
            var pixels = new Color32[2 * height];
            for (int y = 0; y < height; y++)
            {
                Color c = Color.Lerp(bottom, top, y / (float)(height - 1));
                pixels[y * 2] = c;
                pixels[y * 2 + 1] = c;
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            _gradient = Sprite.Create(texture, new Rect(0, 0, 2, height), new Vector2(0.5f, 0.5f), 100f);
            return _gradient;
        }

        /// <summary>Botón de texto alineado a la izquierda sin fondo (estilo menú principal).</summary>
        public static UiButton MenuItem(Transform parent, string name, Vector2 center, Vector2 size, string text, int fontSize)
        {
            UiButton button = UiKit.Button(parent, name, center, size, text, fontSize, new Color(0f, 0f, 0f, 0f));
            button.Label.alignment = TextAnchor.MiddleLeft;
            return button;
        }

        /// <summary>Código corto en español de una posición (POR, DFC, LI…).</summary>
        public static string Code(Position p) => Locale.Get("pos." + (p == Position.Goalkeeper || p == Position.LeftBack || p == Position.RightBack || p == Position.CenterBack || p == Position.DefensiveMidfielder || p == Position.CentralMidfielder || p == Position.AttackingMidfielder || p == Position.LeftMidfielder || p == Position.RightMidfielder || p == Position.LeftWinger || p == Position.RightWinger ? p.ToString() : "Striker"));
    }

    /// <summary>Cinco estrellas (círculos) que resumen la media de un equipo.</summary>
    public sealed class StarRating
    {
        private const float MinRating = 62f;
        private const float RatingPerStar = 3f;
        private readonly Image[] _stars = new Image[5];

        /// <summary>Crea las estrellas centradas en el punto dado.</summary>
        public StarRating(Transform parent, Vector2 center)
        {
            for (int i = 0; i < _stars.Length; i++)
            {
                _stars[i] = UiKit.Panel(parent, "Estrella" + i, center + new Vector2((i - 2) * 26f, 0f), new Vector2(24f, 24f), UiTheme.TextMuted);
                _stars[i].sprite = UiKit.StarSprite;
            }
        }

        /// <summary>Enciende las estrellas según la media.</summary>
        public void Set(float rating)
        {
            int count = Mathf.Clamp(Mathf.RoundToInt((rating - MinRating) / RatingPerStar), 1, 5);
            for (int i = 0; i < _stars.Length; i++)
            {
                _stars[i].color = i < count ? UiTheme.Gold : UiTheme.TextMuted;
            }
        }
    }

    /// <summary>
    /// Dibujo de una camiseta con forma natural (hombros inclinados, cuello redondo, mangas anguladas con puño), su diseño, el escudo del club en el pecho
    /// (del lado izquierdo de quien la usa, a la derecha de la imagen, como en las camisetas reales) y el pantalón con cintura. La forma sale de <see cref="KitSprite"/>.
    /// </summary>
    public sealed class KitPreview
    {
        private const float MinTrimContrast = 0.25f;    // si el color secundario se confunde con la camiseta, el vivo es blanco u oscuro según la luz
        private const float Scale = 0.9f;               // tamaño en pantalla respecto del dibujo de diseño
        private const float ShirtOffsetY = 22f, ShortsOffsetY = -84f;
        private const float CrestSize = 26f;
        private readonly Image _shirt, _shorts;
        private readonly ClubCrest _crest;

        /// <summary>Crea la camiseta centrada en el punto dado.</summary>
        public KitPreview(Transform parent, Vector2 center)
        {
            _shirt = UiKit.Panel(parent, "Camiseta", center + new Vector2(0f, ShirtOffsetY), new Vector2(KitSprite.ShirtGeoW, KitSprite.ShirtGeoH) * Scale, Color.white);
            _crest = new ClubCrest(_shirt.transform, new Vector2(KitSprite.CrestGeoX, KitSprite.CrestGeoY) * Scale, CrestSize);
            _shorts = UiKit.Panel(parent, "Pantalon", center + new Vector2(0f, ShortsOffsetY), new Vector2(KitSprite.ShortsGeoW, KitSprite.ShortsGeoH) * Scale, Color.white);
        }

        /// <summary>Color del vivo (cuello, puños y cintura): el secundario, o blanco/oscuro si se confundiría con la camiseta.</summary>
        private static Color Trim(KitColors kit)
        {
            float dr = kit.Shirt.r - kit.Secondary.r, dg = kit.Shirt.g - kit.Secondary.g, db = kit.Shirt.b - kit.Secondary.b;
            if (Mathf.Sqrt(dr * dr + dg * dg + db * db) >= MinTrimContrast)
            {
                return kit.Secondary;
            }

            return kit.Shirt.grayscale > 0.5f ? new Color(0.1f, 0.1f, 0.12f) : Color.white;
        }

        /// <summary>Muestra una equipación; con el club, la camiseta lleva su escudo en el pecho.</summary>
        /// <param name="kit">Colores y diseño.</param>
        /// <param name="team">Club (null = sin escudo).</param>
        public void Set(KitColors kit, TeamDefinition team = null)
        {
            Color trim = Trim(kit);
            _shirt.sprite = KitSprite.Shirt(kit, trim);
            _shorts.sprite = KitSprite.Shorts(kit.Shorts, trim);
            _crest.SetVisible(team != null);
            if (team != null)
            {
                _crest.Set(team);
            }
        }
    }

    /// <summary>Base de las pantallas de menú: lienzo propio, fondo y lectura de toques.</summary>
    public abstract class MenuScreenBase
    {
        private readonly Vector2[] _taps = new Vector2[PointerInput.MaxPointers];

        /// <summary>Lienzo de la pantalla.</summary>
        protected readonly Canvas Canvas;
        /// <summary>Raíz donde se crean los elementos.</summary>
        protected readonly Transform Root;
        /// <summary>Entrada.</summary>
        protected readonly PointerInput Pointers;

        /// <summary>Crea el lienzo con el fondo del tema (oculto hasta <see cref="Show"/>).</summary>
        protected MenuScreenBase(Transform parent, PointerInput pointers, string name)
        {
            Pointers = pointers;
            Canvas = UiKit.CreateCanvas(name, parent, 5);
            Root = UiKit.CreateArea(Canvas);
            UiTheme.Background(Root);
            Canvas.gameObject.SetActive(false);
        }

        /// <summary>Muestra la pantalla.</summary>
        public virtual void Show()
        {
            Canvas.gameObject.SetActive(true);
        }

        /// <summary>Oculta la pantalla.</summary>
        public virtual void Hide()
        {
            Canvas.gameObject.SetActive(false);
        }

        /// <summary>Se pulsó "atrás" (Esc en el ordenador o el botón atrás de Android).</summary>
        protected bool BackKey => Pointers.Keyboard.PauseDown;

        /// <summary>Toques que empezaron en este fotograma, en unidades del área de diseño. Devuelve cuántos hay en <paramref name="taps"/>.</summary>
        protected int Taps(out Vector2[] taps)
        {
            taps = _taps;
            int n = 0;
            for (int i = 0; i < Pointers.Count; i++)
            {
                if (Pointers.Pointers[i].Phase == PointerPhase.Began)
                {
                    _taps[n++] = UiKit.ToArea(Pointers.Pointers[i].Position);
                }
            }

            return n;
        }

        /// <summary>Crea el título de la pantalla arriba a la izquierda.</summary>
        protected Text Title(string text, string subtitle = null)
        {
            Text title = UiKit.Label(Root, "Titulo", new Vector2(600f, 1005f), new Vector2(1000f, 80f), text, 54, UiTheme.Text, TextAnchor.MiddleLeft);
            UiKit.Panel(Root, "Acento", new Vector2(68f, 1005f), new Vector2(8f, 64f), UiTheme.Accent);
            if (subtitle != null)
            {
                UiKit.Label(Root, "Subtitulo", new Vector2(600f, 950f), new Vector2(1000f, 40f), subtitle, 26, UiTheme.TextDim, TextAnchor.MiddleLeft);
            }

            return title;
        }
    }
}
