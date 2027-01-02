using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Tipografías e imágenes del tema visual. Cada una se crea la primera vez que se usa y se comparte entre todas las pantallas.</summary>
    public static class UiArt
    {
        /// <summary>Desde este tamaño de letra un texto se considera título y usa la tipografía deportiva.</summary>
        public const int TitleFrom = 30;
        /// <summary>La letra de títulos y botones es angosta: se agranda para que se lea igual o mejor en el mismo lugar.</summary>
        public const float NarrowScale = 1.15f;

        private static Font _body, _title, _button;
        private static Sprite _chamfer, _chamferLine, _chamferFade, _slash, _brush, _backdrop;

        /// <summary>Tipografía de textos y datos.</summary>
        public static Font Body => _body != null ? _body : _body = Load("Barlow-Medium");
        /// <summary>Tipografía de títulos: angosta, pesada e inclinada.</summary>
        public static Font Title => _title != null ? _title : _title = Load("BarlowCondensed-ExtraBoldItalic");
        /// <summary>Tipografía de botones.</summary>
        public static Font Button => _button != null ? _button : _button = Load("BarlowCondensed-Bold");

        /// <summary>Panel de esquinas cortadas.</summary>
        public static Sprite Chamfer => _chamfer != null ? _chamfer : _chamfer = Piece(UiArtPixels.Chamfer(), true);
        /// <summary>Contorno de esquinas cortadas.</summary>
        public static Sprite ChamferLine => _chamferLine != null ? _chamferLine : _chamferLine = Piece(UiArtPixels.ChamferLine(), true);
        /// <summary>Tinte de esquinas cortadas que se apaga hacia arriba.</summary>
        public static Sprite ChamferFade => _chamferFade != null ? _chamferFade : _chamferFade = Piece(UiArtPixels.ChamferFade(), true);
        /// <summary>Cinta inclinada.</summary>
        public static Sprite Slash => _slash != null ? _slash : _slash = Piece(UiArtPixels.Slash(), false);
        /// <summary>Pincelada.</summary>
        public static Sprite Brush => _brush != null ? _brush : _brush = Make(UiArtPixels.Brush(), UiArtPixels.BrushWidth, UiArtPixels.BrushHeight, Vector4.zero);
        /// <summary>Fondo de estadio de los menús.</summary>
        public static Sprite Backdrop => _backdrop != null ? _backdrop : _backdrop = Make(UiArtPixels.Backdrop(), UiArtPixels.BackdropWidth, UiArtPixels.BackdropHeight, Vector4.zero);

        /// <summary>Le da a una imagen una de las formas que se estiran por partes.</summary>
        /// <param name="image">Imagen.</param>
        /// <param name="sprite">Forma.</param>
        /// <returns>La misma imagen.</returns>
        public static Image Shape(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            return image;
        }

        /// <summary>Crea una cinta inclinada.</summary>
        /// <param name="parent">Padre.</param>
        /// <param name="name">Nombre.</param>
        /// <param name="center">Centro.</param>
        /// <param name="size">Tamaño.</param>
        /// <param name="color">Color.</param>
        public static Image Ribbon(Transform parent, string name, Vector2 center, Vector2 size, Color color) =>
            Shape(UiKit.Panel(parent, name, center, size, color), Slash);

        private static Sprite _ground;

        /// <summary>La misma toma de cancha en las pantallas de selección.</summary>
        public static void StadiumPanel(Transform parent, Vector2 centre, Vector2 size, Color tint)
        {
            if (_ground == null)
            {
                Texture2D ground = Resources.Load<Texture2D>("MiniStadium/friendly_ground");
                if (ground != null)
                    _ground = Sprite.Create(ground, new Rect(0f, 0f, ground.width, ground.height), new Vector2(0.5f, 0.5f));
            }
            UiKit.Panel(parent, "CanchaDeFondo", centre, size, tint).sprite = _ground;
        }

        // Si el archivo de la tipografía no está, se usa la integrada: el juego se ve distinto, pero nunca sin textos.
        private static Font Load(string file)
        {
            Font font = Resources.Load<Font>("Fonts/" + file);
            return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Sprite Piece(byte[] pixels, bool vertical)
        {
            const float b = UiArtPixels.PieceBorder;
            return Make(pixels, UiArtPixels.PieceSize, UiArtPixels.PieceSize, new Vector4(b, vertical ? b : 0f, b, vertical ? b : 0f));
        }

        private static Sprite Make(byte[] pixels, int width, int height, Vector4 border)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.LoadRawTextureData(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }
    }
}
