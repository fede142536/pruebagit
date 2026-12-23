using Football.Core.Data;
using UnityEngine;
using UnityEngine.UI;
using Football.Core.Domain;

namespace Football.Game
{
    /// <summary>Colores y piezas visuales comunes de los menús (tema «Noche de estadio»: azul noche, acento azul, detalles dorados y un color propio por modo y sección).</summary>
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
        public static readonly Color Panel = new Color(0.047f, 0.078f, 0.145f, 0.92f);
        /// <summary>Fondo opaco de tarjetas, ventanas y avisos (el mismo azul noche de las baldosas).</summary>
        public static readonly Color Card = new Color(0.055f, 0.090f, 0.165f);
        /// <summary>Botón normal.</summary>
        public static readonly Color Button = new Color(0.082f, 0.129f, 0.224f, 0.95f);
        /// <summary>Elemento seleccionado.</summary>
        public static readonly Color Selected = new Color(0.118f, 0.212f, 0.392f, 0.97f);
        /// <summary>Texto sobre los botones de acento (verde claro): casi negro, como en el diseño.</summary>
        public static readonly Color OnAccent = new Color(0.039f, 0.055f, 0.094f);
        /// <summary>Borde de los elementos inactivos (líneas del diseño).</summary>
        public static readonly Color Line = new Color(0.180f, 0.267f, 0.420f);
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

        private const float FrameBorder = 2f;
        private const float WideFrame = 600f;                             // desde este ancho el panel lleva la cinta de color
        private static readonly Vector2 FrameRibbon = new Vector2(130f, 8f);

        /// <summary>Panel del tema: esquinas cortadas, borde fino y, en los paneles anchos, una cinta de color arriba. Devuelve la imagen de relleno.</summary>
        /// <param name="parent">Padre.</param>
        /// <param name="name">Nombre.</param>
        /// <param name="center">Centro.</param>
        /// <param name="size">Tamaño.</param>
        public static Image Frame(Transform parent, string name, Vector2 center, Vector2 size)
        {
            UiArt.Shape(UiKit.Panel(parent, name + "Borde", center, size, Line), UiArt.ChamferLine); // solo el contorno: el relleno es translúcido y no debe teñirse
            Image fill = UiArt.Shape(UiKit.Panel(parent, name, center, size - new Vector2(2f * FrameBorder, 2f * FrameBorder), Panel), UiArt.Chamfer);
            if (size.x >= WideFrame)
            {
                UiArt.Ribbon(parent, name + "Cinta", center + new Vector2(size.x * 0.5f - FrameRibbon.x * 0.5f - 24f, size.y * 0.5f), FrameRibbon, Accent);
            }

            return fill;
        }

        private const float HeadingMark = 10f, HeadingIndent = 26f;

        /// <summary>Título de un panel alineado a la izquierda, con una marca dorada inclinada delante. Mismos parámetros que <see cref="UiKit.Label"/>.</summary>
        /// <param name="parent">Padre.</param>
        /// <param name="name">Nombre.</param>
        /// <param name="center">Centro del recuadro (incluye la marca).</param>
        /// <param name="size">Tamaño del recuadro.</param>
        /// <param name="text">Texto.</param>
        /// <param name="fontSize">Tamaño de letra.</param>
        /// <param name="color">Color.</param>
        public static Text Heading(Transform parent, string name, Vector2 center, Vector2 size, string text, int fontSize, Color color)
        {
            Image mark = UiKit.Panel(parent, name + "Marca", new Vector2(center.x - size.x * 0.5f + HeadingMark, center.y), new Vector2(HeadingMark, fontSize), Gold);
            mark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -12f); // la misma inclinación que la letra
            return UiKit.Label(parent, name, center + new Vector2(HeadingIndent * 0.5f, 0f), size - new Vector2(HeadingIndent, 0f), text, fontSize, color, TextAnchor.MiddleLeft);
        }

        /// <summary>Borde de un panel creado con <see cref="Frame"/> (para cambiarle el color, por ejemplo al elegirlo).</summary>
        /// <param name="fill">Imagen devuelta por <see cref="Frame"/>.</param>
        public static Image FrameEdge(Image fill) => fill.transform.parent.Find(fill.name + "Borde").GetComponent<Image>();

        private static readonly Color Night = new Color(0.024f, 0.043f, 0.094f);
        private static readonly Vector2 BackdropSize = new Vector2(2560f, 1440f); // cubre de 4:3 a 21:9; más allá queda el color liso

        /// <summary>Fondo opaco a pantalla completa: noche azul con luces de estadio y bandas diagonales.</summary>
        /// <param name="parent">Padre.</param>
        public static void Background(Transform parent)
        {
            // Opaco: detrás no debe verse la portada 3D (TitleStage).
            UiKit.Panel(parent, "FondoLiso", UiKit.Reference * 0.5f, UiKit.FullScreenSize, Night);
            UiKit.Panel(parent, "FondoEstadio", UiKit.Reference * 0.5f, BackdropSize, Color.white).sprite = UiArt.Backdrop;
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
            Image brush = UiKit.Panel(Root, "Pincelada", new Vector2(400f, 1003f), new Vector2(760f, 100f), UiTheme.AccentDark);
            brush.sprite = UiArt.Brush;
            Text title = UiKit.Label(Root, "Titulo", new Vector2(600f, 1005f), new Vector2(1000f, 80f), text.ToUpperInvariant(), 54, UiTheme.Text, TextAnchor.MiddleLeft);
            if (subtitle != null)
            {
                UiKit.Label(Root, "Subtitulo", new Vector2(600f, 932f), new Vector2(1000f, 34f), subtitle, 24, UiTheme.TextDim, TextAnchor.MiddleLeft);
            }

            return title;
        }
    }
}
