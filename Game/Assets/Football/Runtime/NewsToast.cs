using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Aviso emergente de una noticia nueva del buzón: una tarjeta arriba, con la campana, el tema y el texto, que se retira sola a los pocos segundos.</summary>
    public sealed class NewsToast
    {
        private const float CenterX = 960f, CenterY = 905f, Width = 1100f, Height = 120f, Seconds = 5f, IconSize = 54f;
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
            _bell = new IconView(g, "Campana", new Vector2(CenterX - Width * 0.5f + 60f, CenterY), IconSize);
            _tag = UiKit.Label(g, "Tema", new Vector2(CenterX + 40f, CenterY + 32f), new Vector2(Width - 180f, 30f), string.Empty, 20, UiTheme.Accent, TextAnchor.MiddleLeft);
            _text = UiKit.Label(g, "Texto", new Vector2(CenterX + 40f, CenterY - 14f), new Vector2(Width - 180f, 70f), string.Empty, 22, UiTheme.Text, TextAnchor.UpperLeft);
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _root.SetActive(false);
        }

        /// <summary>Muestra una noticia nueva.</summary>
        /// <param name="category">Tema (ya traducido).</param>
        /// <param name="text">Texto de la noticia.</param>
        public void Show(string category, string text)
        {
            _tag.text = Locale.Get("news.toast.new") + " · " + category;
            _text.text = text;
            _bell.Set(TileIconKind.Bell, UiTheme.AccentStrong, UiTheme.Card);
            _timer = Seconds;
            _root.SetActive(true);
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

        /// <summary>Oculta el aviso ya.</summary>
        public void Hide()
        {
            _timer = 0f;
            _root.SetActive(false);
        }
    }
}
