using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>Pieza de tela que está en la imagen de <see cref="StandBanners"/>.</summary>
    public enum BannerPiece
    {
        /// <summary>Telón gigante con el nombre del club.</summary>
        Tifo,
        /// <summary>Banderón con el retrato de un ídolo.</summary>
        IdolA,
        /// <summary>Banderón con el retrato de otro ídolo.</summary>
        IdolB,
        /// <summary>Bandera con el diseño de la titular.</summary>
        FlagFirst,
        /// <summary>Bandera a franjas.</summary>
        FlagBands,
        /// <summary>Bandera con el diseño de la suplente y la inicial del club.</summary>
        FlagSecond,
        /// <summary>Bandera con el nombre del club.</summary>
        FlagName,
        /// <summary>Cinta larga a franjas.</summary>
        Ribbon,
        /// <summary>Blanco liso (mástiles).</summary>
        Plain,
        /// <summary>Primer trapo: los demás van a continuación.</summary>
        Rag
    }

    /// <summary>
    /// Las telas que la hinchada lleva a la cancha, en una sola imagen que se arma al empezar el partido con los colores y el nombre del club: el telón, dos banderones con el
    /// retrato de un ídolo (personas inventadas, con el mismo cuerpo que los jugadores), banderas, una cinta y trapos con frases pintadas con pincel.
    /// Las cuelga <see cref="ClothSheet"/>, que las hace ondear.
    /// </summary>
    public sealed class StandBanners
    {
        /// <summary>Cantidad de trapos distintos.</summary>
        public const int Rags = 10;

        private const int Size = 1024, Slot = 1, RagWidth = 512, RagHeight = 70, RagBottom = 674, Caption = 82;
        private const float WorldHeight = 4f, Metre = Size / WorldHeight, Behind = 2f, Before = -2f, Waist = 0.9f, IdolYaw = 176f;
        private static readonly RectInt[] Areas =
        {
            new RectInt(0, 0, 1024, 300), new RectInt(0, 300, 256, 374), new RectInt(256, 300, 256, 374),
            new RectInt(512, 300, 256, 150), new RectInt(768, 300, 256, 150), new RectInt(512, 450, 256, 150), new RectInt(768, 450, 256, 150),
            new RectInt(512, 600, 512, 40), new RectInt(512, 640, 512, 34)
        };
        private static readonly Color Ink = new Color(0.05f, 0.05f, 0.07f), Chalk = new Color(0.94f, 0.94f, 0.92f);

        private readonly KitColors _first, _second;
        private readonly string _club, _flag, _caption;
        private readonly string[] _phrases;
        private readonly StudioPhoto _photo;

        /// <summary>Material de las telas.</summary>
        public Material Material { get; }

        /// <summary>La imagen.</summary>
        public Texture Photo => _photo.Texture;

        /// <summary>Hay con qué dibujar las telas (si no, quedan las tablas de <see cref="StandDecor"/>).</summary>
        public static bool Available => Materials.ClothAvailable && Materials.PlayerShaderAvailable;

        /// <summary>Pinta las telas de un club.</summary>
        /// <param name="first">Camiseta titular.</param>
        /// <param name="second">Camiseta suplente.</param>
        /// <param name="club">Nombre del club para el telón (<see cref="ClubWords"/>).</param>
        /// <param name="flag">Nombre del club para las banderas.</param>
        /// <param name="caption">Leyenda de los banderones.</param>
        /// <param name="phrases">Frases de los trapos.</param>
        public StandBanners(KitColors first, KitColors second, string club, string flag, string caption, string[] phrases)
        {
            _first = first;
            _second = second;
            _club = club ?? string.Empty;
            _flag = flag ?? string.Empty;
            _caption = caption;
            _phrases = phrases;
            Material = Materials.CreateCloth();
            _photo = new StudioPhoto("Telas", Slot, Size, Size, WorldHeight, Arrange);
            Material.mainTexture = _photo.Texture;
        }

        /// <summary>Lugar de una pieza en la imagen, en coordenadas de textura (x, y = abajo a la izquierda; z, w = arriba a la derecha).</summary>
        /// <param name="piece">Pieza.</param>
        /// <param name="rag">Número de trapo, si la pieza es un trapo.</param>
        /// <returns>El recuadro, sin el borde (así no asoma la pieza de al lado).</returns>
        public static Vector4 Uv(BannerPiece piece, int rag = 0)
        {
            RectInt a = AreaOf(piece, rag);
            const float Edge = 1.5f;
            return new Vector4((a.xMin + Edge) / Size, (a.yMin + Edge) / Size, (a.xMax - Edge) / Size, (a.yMax - Edge) / Size);
        }

        /// <summary>Ancho de una pieza por cada metro de alto.</summary>
        /// <param name="piece">Pieza.</param>
        /// <returns>La proporción.</returns>
        public static float Aspect(BannerPiece piece)
        {
            RectInt a = AreaOf(piece, 0);
            return a.width / (float)a.height;
        }

        private static RectInt AreaOf(BannerPiece piece, int rag) =>
            piece == BannerPiece.Rag ? new RectInt(rag % 2 * RagWidth, RagBottom + rag / 2 * RagHeight, RagWidth, RagHeight) : Areas[(int)piece];

        private void Arrange(StudioPhoto photo)
        {
            var canvas = new BannerCanvas(Size);
            PaintTifo(canvas);
            PaintIdol(canvas, BannerPiece.IdolA, _first.Secondary);
            PaintIdol(canvas, BannerPiece.IdolB, _first.Shirt);
            PaintFlags(canvas);
            for (int i = 0; i < Rags; i++)
            {
                PaintRag(canvas, i);
            }

            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(canvas.Pixels);
            texture.Apply(false, true);
            Material paint = Materials.CreateTextured(texture, Color.white);
            photo.Borrow(texture);
            if (paint == null)
            {
                return;
            }

            photo.Borrow(paint);
            Plate(photo, paint, new RectInt(0, 0, Size, Size), Behind);
            Portrait(photo, BannerPiece.IdolA, 0);
            Portrait(photo, BannerPiece.IdolB, 1);
            // Lo que queda por delante de los retratos: la leyenda, y el telón que les tapa las piernas.
            RectInt idols = Areas[(int)BannerPiece.IdolA];
            Plate(photo, paint, new RectInt(0, 0, idols.width * 2, idols.y + Caption), Before);
        }

        private static void Plate(StudioPhoto photo, Material paint, RectInt area, float depth)
        {
            float x0 = area.xMin / Metre, x1 = area.xMax / Metre, y0 = area.yMin / Metre, y1 = area.yMax / Metre, u0 = area.xMin / (float)Size, u1 = area.xMax / (float)Size, v0 = area.yMin / (float)Size, v1 = area.yMax / (float)Size;
            var mesh = new Mesh { name = "Telas" };
            mesh.SetVertices(new List<Vector3> { new Vector3(x0, y0, depth), new Vector3(x0, y1, depth), new Vector3(x1, y1, depth), new Vector3(x1, y0, depth) });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0) });
            mesh.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            photo.Meshes.Add(mesh);
            var go = new GameObject("Telas");
            go.transform.SetParent(photo.Set, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void Portrait(StudioPhoto photo, BannerPiece piece, int person)
        {
            RectInt area = Areas[(int)piece];
            var spec = new BodySpec
            {
                Skin = MatchView.SkinTones[person == 0 ? 1 : 2], Hair = MatchView.HairColors[person == 0 ? 1 : 0], HairStyle = person == 0 ? SkinnedBodyGeometry.LongStyle : 4, FacialHair = person == 0 ? 0 : 1,
                FaceVariant = person == 0 ? 6 : 11, Shirt = _first.Shirt, Secondary = _first.Secondary, Pattern = (int)_first.Pattern, Shorts = _first.Shorts, Socks = _first.Socks, Boots = Ink, Crest = -1
            };
            var baker = new FigureBaker();
            var feet = new Vector3((area.x + area.width * 0.5f) / Metre, (area.y + Caption) / Metre - Waist, 0f);
            baker.Add(SkinnedBodyGeometry.Build(spec, 0), person == 0 ? FanPoses.Crossed(1f) : FanPoses.Crossed(-1f), feet, person == 0 ? IdolYaw : -IdolYaw, 1f);
            baker.Attach("Idolo", photo.Set, photo.Meshes, false);
        }

        private void PaintTifo(BannerCanvas canvas)
        {
            RectInt area = Areas[(int)BannerPiece.Tifo];
            const int Border = 26, Stripes = 9;
            canvas.Pattern(area, _first, Stripes);
            canvas.Fill(new RectInt(area.x, area.y, area.width, Border), _first.Secondary);
            canvas.Fill(new RectInt(area.x, area.yMax - Border, area.width, Border), _first.Secondary);
            Letters(canvas, _club, area, 0.56f, 0.24f, 0.07f, 0);
        }

        private void PaintIdol(BannerCanvas canvas, BannerPiece piece, Color back)
        {
            RectInt area = Areas[(int)piece];
            Color other = Near(back, _first.Secondary) ? _first.Shirt : _first.Secondary;
            canvas.Fill(area, back);
            const int Border = 12;
            canvas.Fill(new RectInt(area.x, area.yMax - Border, area.width, Border), other);
            var caption = new RectInt(area.x, area.y, area.width, Caption);
            canvas.Fill(caption, other);
            Letters(canvas, _caption, caption, 0.62f, 0.2f, 0f, 41 + (int)piece);
        }

        private void PaintFlags(BannerCanvas canvas)
        {
            const int Stripes = 6;
            canvas.Pattern(Areas[(int)BannerPiece.FlagFirst], _first, Stripes);
            RectInt second = Areas[(int)BannerPiece.FlagSecond];
            canvas.Pattern(second, _second, Stripes);
            Letters(canvas, _club.Length > 0 ? _club.Substring(0, 1) : string.Empty, second, 0.62f, 0.26f, 0.09f, 0);
            RectInt bands = Areas[(int)BannerPiece.FlagBands];
            canvas.Fill(bands, _first.Shirt);
            canvas.Fill(new RectInt(bands.x, bands.y + bands.height / 3, bands.width, bands.height / 3), _first.Secondary);
            RectInt name = Areas[(int)BannerPiece.FlagName];
            canvas.Fill(name, _first.Secondary);
            const int Edge = 22;
            canvas.Fill(new RectInt(name.x, name.y, name.width, Edge), _first.Shirt);
            canvas.Fill(new RectInt(name.x, name.yMax - Edge, name.width, Edge), _first.Shirt);
            Letters(canvas, _flag, name, 0.42f, 0.22f, 0f, 0);
            RectInt ribbon = Areas[(int)BannerPiece.Ribbon];
            canvas.Fill(ribbon, _first.Shirt);
            canvas.Fill(new RectInt(ribbon.x + ribbon.width / 3, ribbon.y, ribbon.width / 3, ribbon.height), _first.Secondary); // las franjas van a lo largo de la cinta
            canvas.Fill(Areas[(int)BannerPiece.Plain], Chalk);
        }

        /// <summary>Un trapo: fondo de un color del club (o blanco, o partido en dos) y una frase a pulso.</summary>
        private void PaintRag(BannerCanvas canvas, int index)
        {
            RectInt area = AreaOf(BannerPiece.Rag, index);
            const int Edge = 5, Kinds = 5;
            int kind = index % Kinds;
            Color back = kind == 0 ? _first.Shirt : kind == 1 ? _first.Secondary : kind == 2 ? Chalk : kind == 3 ? _first.Shirt : _first.Secondary, edge = Near(back, _first.Shirt) ? _first.Secondary : _first.Shirt;
            canvas.Fill(area, back);
            if (kind == 3)
            {
                canvas.Fill(new RectInt(area.x, area.y, area.width, area.height / 4), _first.Secondary);
                canvas.Fill(new RectInt(area.x, area.yMax - area.height / 4, area.width, area.height / 4), _first.Secondary);
            }
            else if (kind != 2)
            {
                canvas.Fill(new RectInt(area.x, area.y, area.width, Edge), edge);
                canvas.Fill(new RectInt(area.x, area.yMax - Edge, area.width, Edge), edge);
            }

            string text = _phrases.Length > 0 ? _phrases[index % _phrases.Length] : _club;
            Letters(canvas, text, new RectInt(area.x, area.y + Edge, area.width, area.height - Edge * 2), 0.6f, 0.19f, kind == 3 ? 0.06f : 0f, 100 + index * 13);
        }

        /// <summary>Escribe con el color del club que mejor se lee sobre lo que hay debajo.</summary>
        private void Letters(BannerCanvas canvas, string text, RectInt area, float height, float weight, float border, int seed)
        {
            Color under = canvas.Average(new RectInt(area.x, area.y + area.height / 3, area.width, area.height / 3)), best = Chalk;
            float most = 0f;
            foreach (Color c in new[] { _first.Secondary, _first.Shirt, Chalk, Ink })
            {
                float contrast = Mathf.Abs(c.grayscale - under.grayscale) + 0.25f * (Mathf.Abs(c.r - under.r) + Mathf.Abs(c.g - under.g) + Mathf.Abs(c.b - under.b));
                if (contrast > most * 1.25f)
                {
                    most = contrast; // el primero que alcanza: los colores del club antes que el blanco y el negro
                    best = c;
                }
            }

            canvas.Write(text, area, height, weight, best, best.grayscale > 0.5f ? Ink : Chalk, border, seed);
        }

        private static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.12f;

        /// <summary>Se llama una vez por cuadro: termina la imagen (o la repite, si el teléfono la descartó).</summary>
        public void Tick()
        {
            if (_photo.Tick())
            {
                Material.mainTexture = _photo.Texture;
            }
        }

        /// <summary>Libera la imagen y su material.</summary>
        public void Destroy()
        {
            _photo.Destroy();
            Object.Destroy(Material);
        }
    }
}
