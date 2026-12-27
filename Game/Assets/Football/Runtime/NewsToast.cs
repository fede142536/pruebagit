using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Aviso emergente de una noticia nueva del buzón: un renglón al pie, con la campana, el tema y el texto, que se retira solo a los pocos segundos.
    /// Abajo de todo no tapa ningún botón: arriba cubría las solapas de cada pantalla y, al tocarlas, abría el buzón.</summary>
    public sealed class NewsToast
    {
        private const float CenterX = 960f, CenterY = 28f, Width = 1850f, Height = 50f, Seconds = 5f, IconSize = 38f, TagWidth = 430f, TextWidth = 1230f;
        private readonly GameObject _root;
        private readonly Text _tag, _text;
        private readonly IconView _bell;
        private float _timer;

        /// <summary>Crea el aviso (oculto).</summary>
        /// <param name="parent">Área de diseño de la carrera.</param>
        public NewsToast(Transform parent)
        {
            Transform g = CareerPage.CreateGroup(parent, "AvisoNoticia");
            _root = g.gameObject;
            UiArt.Shape(UiKit.Panel(g, "Borde", new Vector2(CenterX, CenterY), new Vector2(Width + 6f, Height + 6f), UiTheme.AccentStrong), UiArt.Chamfer);
            UiArt.Shape(UiKit.Panel(g, "Fondo", new Vector2(CenterX, CenterY), new Vector2(Width, Height), UiTheme.Card), UiArt.Chamfer);
            _bell = new IconView(g, "Campana", new Vector2(CenterX - Width * 0.5f + 36f, CenterY), IconSize);
            _tag = UiKit.Label(g, "Tema", new Vector2(CenterX - Width * 0.5f + 70f + TagWidth * 0.5f, CenterY), new Vector2(TagWidth, Height), string.Empty, 23, UiTheme.Accent, TextAnchor.MiddleLeft);
            _text = UiKit.Label(g, "Texto", new Vector2(CenterX + Width * 0.5f - 30f - TextWidth * 0.5f, CenterY), new Vector2(TextWidth, Height), string.Empty, 27, UiTheme.Text, TextAnchor.MiddleLeft);
            UiKit.FitToBox(_tag);
            UiKit.FitToBox(_text); // la noticia larga se achica hasta entrar en el renglón
            _root.SetActive(false);
        }

        /// <summary>Muestra una noticia nueva.</summary>
        /// <param name="category">Tema (ya traducido).</param>
        /// <param name="text">Texto de la noticia.</param>
        /// <param name="waiting">Cuántas esperan su turno detrás de esta.</param>
        public void Show(string category, string text, int waiting = 0)
        {
            _tag.text = Locale.Get("news.toast.new") + " · " + category + (waiting > 0 ? "  (+" + waiting + ")" : string.Empty);
            _text.text = text;
            _bell.Set(TileIconKind.Bell, UiTheme.AccentStrong, UiTheme.Card);
            _timer = Seconds;
            _root.transform.SetAsLastSibling(); // tapa la línea de pie, que vuelve cuando el aviso se va
            _root.SetActive(true);
        }

        /// <summary>Resume en un solo aviso las noticias que se juntaron.</summary>
        /// <param name="count">Cuántas son.</param>
        public void ShowMany(int count)
        {
            Show(string.Empty, CareerText.Format("news.toast.many", count));
            _tag.text = Locale.Get("news.toast.several");
        }

        /// <summary>Se retira sola; se llama cada cuadro.</summary>
        /// <param name="deltaTime">Segundos del cuadro.</param>
        public void Tick(float deltaTime)
        {
            if (_timer <= 0f)
            {
                return;
            }

            _timer -= deltaTime;
            if (_timer <= 0f)
            {
                _root.SetActive(false);
            }
        }

        /// <summary>El aviso está a la vista.</summary>
        public bool Visible => _root.activeSelf;

        /// <summary>El toque cae en el aviso (y está a la vista).</summary>
        /// <param name="p">Punto.</param>
        public bool Contains(Vector2 p) => Visible && Mathf.Abs(p.x - CenterX) <= Width * 0.5f && Mathf.Abs(p.y - CenterY) <= Height * 0.5f;

        /// <summary>Oculta el aviso ya.</summary>
        public void Hide()
        {
            _timer = 0f;
            _root.SetActive(false);
        }
    }
}
