using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Lo que muestra una baldosa del menú.</summary>
    public struct TileSpec
    {
        /// <summary>Título (ya traducido).</summary>
        public string Title;
        /// <summary>Texto chico debajo del título (puede quedar vacío).</summary>
        public string Subtitle;
        /// <summary>Dato destacado abajo a la derecha (por ejemplo «US$», una cantidad o una marca); vacío si no hay.</summary>
        public string Badge;
        /// <summary>Icono dibujado arriba a la derecha.</summary>
        public TileIconKind Icon;
        /// <summary>Se puede abrir (si no, se ve apagada).</summary>
        public bool Enabled;
        /// <summary>Color propio de la baldosa (cinta, icono y relleno al elegirla); transparente = el color de acento común.</summary>
        public Color Tint;
    }

    /// <summary>
    /// Cuadrícula de baldosas del estilo de los menús de los juegos de fútbol de consola: cada baldosa tiene el título arriba a la izquierda, un texto chico debajo, su color en una cinta inclinada,
    /// un dato abajo a la derecha y un número de orden de fondo; la elegida se resalta con el color de acento. Se crea una vez (con un máximo de baldosas) y se
    /// vuelve a llenar con <see cref="SetTiles"/>; no crea nada por fotograma.
    /// </summary>
    public sealed class TileGrid
    {
        private static readonly Color Idle = new Color(0.059f, 0.098f, 0.180f, 0.97f);
        private static readonly Color IdleEdge = UiTheme.Line;
        private static readonly Color Disabled = new Color(0.043f, 0.067f, 0.118f, 0.92f);
        private static readonly Color Ink = new Color(0.961f, 0.965f, 0.980f);
        private static readonly Color InkDim = new Color(0.745f, 0.765f, 0.824f);
        private static readonly Color InkOnSelected = new Color(0.039f, 0.055f, 0.094f);
        private const float RibbonHeight = 14f, RibbonWidth = 96f, TintAlpha = 0.38f;
        private const float Border = 3f, Pad = 22f, TitleHeight = 84f, SubtitleHeight = 80f, SubtitleGap = 2f, BadgeHeight = 40f, TitleNumberRoom = 100f, IconSize = 80f; // el título deja lugar al número de fondo de la esquina
        private const int TitleSize = 36, TitleSizeSelected = 38, SubtitleSize = 22, BadgeSize = 28;

        private readonly Image[] _edge, _fill, _glow, _ribbon;
        private readonly Color[] _tint;
        private readonly Text[] _title, _subtitle, _badge;
        private readonly Image[][] _icon;       // por baldosa, las piezas del icono (se reutilizan)
        private readonly IconShape[][] _shapes;  // las piezas que dibuja cada baldosa ahora
        private readonly Color[] _fillNow;
        private readonly Vector2[] _center;
        private readonly Vector2 _tileSize;
        private readonly Vector2 _topLeft;
        private readonly int _columns;
        private readonly float _gap;
        private readonly List<bool> _enabled = new List<bool>();
        private int _count;

        /// <summary>Baldosa resaltada (−1 si no hay).</summary>
        public int Selected { get; private set; } = -1;

        /// <summary>Cantidad de baldosas que se muestran.</summary>
        public int Count => _count;

        /// <summary>Crea la cuadrícula (sin baldosas hasta <see cref="SetTiles"/>).</summary>
        /// <param name="parent">Área de diseño donde se dibuja.</param>
        /// <param name="name">Nombre del grupo.</param>
        /// <param name="maxTiles">Máximo de baldosas que va a tener.</param>
        /// <param name="columns">Columnas.</param>
        /// <param name="topLeft">Esquina de arriba a la izquierda de la primera baldosa.</param>
        /// <param name="tileSize">Tamaño de una baldosa.</param>
        /// <param name="gap">Separación entre baldosas.</param>
        public TileGrid(Transform parent, string name, int maxTiles, int columns, Vector2 topLeft, Vector2 tileSize, float gap)
        {
            _columns = Mathf.Max(1, columns);
            _topLeft = topLeft;
            _tileSize = tileSize;
            _gap = gap;
            _edge = new Image[maxTiles];
            _fill = new Image[maxTiles];
            _glow = new Image[maxTiles];
            _ribbon = new Image[maxTiles];
            _tint = new Color[maxTiles];
            _title = new Text[maxTiles];
            _subtitle = new Text[maxTiles];
            _badge = new Text[maxTiles];
            _icon = new Image[maxTiles][];
            _shapes = new IconShape[maxTiles][];
            _fillNow = new Color[maxTiles];
            _center = new Vector2[maxTiles];
            for (int i = 0; i < maxTiles; i++)
            {
                int row = i / _columns, col = i % _columns;
                _center[i] = new Vector2(topLeft.x + tileSize.x * 0.5f + col * (tileSize.x + gap), topLeft.y - tileSize.y * 0.5f - row * (tileSize.y + gap));
                Vector2 c = _center[i];
                _edge[i] = UiArt.Shape(UiKit.Panel(parent, name + "Borde" + i, c, tileSize, IdleEdge), UiArt.Chamfer);
                Vector2 inner = tileSize - new Vector2(2f * Border, 2f * Border);
                _fill[i] = UiArt.Shape(UiKit.Panel(parent, name + "Fondo" + i, c, inner, Idle), UiArt.Chamfer);
                _glow[i] = UiArt.Shape(UiKit.Panel(parent, name + "Tinte" + i, c, inner, Color.clear), UiArt.ChamferFade);
                _ribbon[i] = UiArt.Ribbon(parent, name + "Cinta" + i, c + new Vector2(-tileSize.x * 0.5f + Pad + RibbonWidth * 0.5f, -tileSize.y * 0.5f + Pad + RibbonHeight * 0.5f),
                    new Vector2(RibbonWidth, RibbonHeight), InkDim);
                _icon[i] = new Image[TileIcons.MaxShapes];
                _shapes[i] = new IconShape[0];
                for (int k = 0; k < TileIcons.MaxShapes; k++)
                {
                    _icon[i][k] = UiKit.Panel(parent, name + "Icono" + i + "_" + k, c, Vector2.one, InkDim);
                    _icon[i][k].gameObject.SetActive(false);
                }

                float left = c.x - tileSize.x * 0.5f + Pad, width = tileSize.x - 2f * Pad;
                _title[i] = UiKit.Label(parent, name + "Titulo" + i, new Vector2(left + (width - TitleNumberRoom) * 0.5f, c.y + tileSize.y * 0.5f - Pad - TitleHeight * 0.5f), new Vector2(width - TitleNumberRoom, TitleHeight),
                    string.Empty, TitleSize, Ink, TextAnchor.UpperLeft);
                _title[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                _subtitle[i] = UiKit.Label(parent, name + "Texto" + i, new Vector2(left + width * 0.5f, c.y + tileSize.y * 0.5f - Pad - TitleHeight - SubtitleGap - SubtitleHeight * 0.5f), new Vector2(width, SubtitleHeight), // justo debajo del título, que puede ocupar dos renglones
                    string.Empty, SubtitleSize, InkDim, TextAnchor.UpperLeft);
                _subtitle[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                _badge[i] = UiKit.Label(parent, name + "Dato" + i, new Vector2(left + width * 0.5f, c.y - tileSize.y * 0.5f + Pad + BadgeHeight * 0.5f), new Vector2(width, BadgeHeight),
                    string.Empty, BadgeSize, InkDim, TextAnchor.MiddleRight);
                _badge[i].font = UiArt.Button;
                SetActive(i, false);
            }
        }

        /// <summary>Llena la cuadrícula; las baldosas que sobran se ocultan. La primera queda resaltada.</summary>
        /// <param name="tiles">Contenido de cada baldosa (como mucho el máximo que se pidió al crearla).</param>
        public void SetTiles(IList<TileSpec> tiles)
        {
            _count = Mathf.Min(tiles.Count, _edge.Length);
            _enabled.Clear();
            for (int i = 0; i < _edge.Length; i++)
            {
                bool used = i < _count;
                SetActive(i, used);
                if (!used)
                {
                    continue;
                }

                TileSpec t = tiles[i];
                _enabled.Add(t.Enabled);
                _tint[i] = t.Tint.a > 0f ? t.Tint : UiTheme.Accent;
                _title[i].text = (t.Title ?? string.Empty).ToUpperInvariant();
                _subtitle[i].text = (t.Subtitle ?? string.Empty).Replace('\n', ' '); // los renglones los corta el ancho de la baldosa
                _badge[i].text = t.Badge ?? string.Empty;
                SetIcon(i, t.Icon);
            }

            Select(_count > 0 ? 0 : -1);
        }

        /// <summary>Resalta una baldosa.</summary>
        /// <param name="index">Posición (o −1 para ninguna).</param>
        public void Select(int index)
        {
            Selected = index >= _count ? _count - 1 : index;
            for (int i = 0; i < _count; i++)
            {
                bool on = i == Selected, enabled = _enabled[i];
                Color tint = _tint[i];
                _edge[i].color = on ? Color.Lerp(tint, Color.white, 0.35f) : IdleEdge;
                _ribbon[i].color = on ? InkOnSelected : enabled ? tint : IdleEdge;
                _glow[i].color = enabled && !on ? new Color(tint.r, tint.g, tint.b, TintAlpha) : Color.clear; // las demás se tiñen desde abajo; el relleno entero, solo en la elegida
                _fillNow[i] = on ? tint : enabled ? Idle : Disabled;
                _fill[i].color = _fillNow[i];
                PaintIcon(i, on);
                _title[i].color = on ? InkOnSelected : enabled ? Ink : InkDim;
                UiKit.SetFontSize(_title[i], on ? TitleSizeSelected : TitleSize);
                _subtitle[i].color = on ? InkOnSelected : InkDim;
                _badge[i].color = on ? InkOnSelected : InkDim;
            }
        }

        /// <summary>Qué baldosa está bajo un punto del área de diseño (−1 si ninguna).</summary>
        /// <param name="point">Punto.</param>
        public int Hit(Vector2 point)
        {
            for (int i = 0; i < _count; i++)
            {
                Vector2 c = _center[i];
                if (Mathf.Abs(point.x - c.x) <= _tileSize.x * 0.5f && Mathf.Abs(point.y - c.y) <= _tileSize.y * 0.5f)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>La baldosa se puede abrir.</summary>
        /// <param name="index">Posición.</param>
        public bool IsEnabled(int index) => index >= 0 && index < _enabled.Count && _enabled[index];

        /// <summary>Cambia el dato de abajo a la derecha de una baldosa (por ejemplo la moneda elegida).</summary>
        /// <param name="index">Posición.</param>
        /// <param name="badge">Texto nuevo.</param>
        public void SetBadge(int index, string badge)
        {
            if (index >= 0 && index < _count)
            {
                _badge[index].text = badge ?? string.Empty;
            }
        }

        // Coloca las piezas del icono arriba a la derecha de la baldosa.
        private void SetIcon(int i, TileIconKind kind)
        {
            IconShape[] shapes = TileIcons.Shapes(kind);
            _shapes[i] = shapes;
            Vector2 centre = _center[i] + new Vector2(_tileSize.x * 0.5f - Pad - IconSize * 0.5f, _tileSize.y * 0.5f - Pad - IconSize * 0.5f);
            float scale = IconSize / 100f;
            for (int k = 0; k < TileIcons.MaxShapes; k++)
            {
                bool used = k < shapes.Length;
                _icon[i][k].gameObject.SetActive(used);
                if (!used)
                {
                    continue;
                }

                IconShape sh = shapes[k];
                RectTransform rect = _icon[i][k].rectTransform;
                rect.anchoredPosition = centre + new Vector2(sh.X, sh.Y) * scale;
                rect.sizeDelta = new Vector2(sh.W, sh.H) * scale;
                rect.localRotation = Quaternion.Euler(0f, 0f, sh.Rotation);
                _icon[i][k].sprite = sh.Circle ? UiKit.CircleSprite : null;
            }
        }

        private void PaintIcon(int i, bool on)
        {
            Color ink = on ? InkOnSelected : (_enabled[i] ? _tint[i] : InkDim);
            for (int k = 0; k < _shapes[i].Length; k++)
            {
                _icon[i][k].color = _shapes[i][k].Cut ? _fillNow[i] : ink;
            }
        }

        private void SetActive(int i, bool active)
        {
            _edge[i].gameObject.SetActive(active);
            _fill[i].gameObject.SetActive(active);
            _glow[i].gameObject.SetActive(active);
            _ribbon[i].gameObject.SetActive(active);
            _title[i].gameObject.SetActive(active);
            _subtitle[i].gameObject.SetActive(active);
            _badge[i].gameObject.SetActive(active);
            if (!active)
            {
                foreach (Image piece in _icon[i])
                {
                    piece.gameObject.SetActive(false);
                }
            }
        }
    }
}
