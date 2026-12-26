using UnityEngine;
using UnityEngine.UI;
using Football.Core.Data;

namespace Football.Game
{
    /// <summary>
    /// El cartel de la fiesta de campeón: una franja al pie con el escudo del club, «¡CAMPEÓN!» en dorado y, abajo, el club y el título ganado. También dibuja el destello blanco de
    /// las cámaras en la foto. Se crea una vez; solo presenta, no toca el motor.
    /// </summary>
    public sealed class ChampionCard
    {
        private static readonly Color Dim = new Color(0.04f, 0.06f, 0.09f, 0.9f), Gold = new Color(1f, 0.82f, 0.3f), Soft = new Color(0.92f, 0.95f, 0.97f);
        private const float CenterX = 960f, CenterY = 160f, Width = 1080f, Height = 172f, StripeHeight = 10f, CrestSize = 176f, CrestInset = 128f, TextInset = 232f;
        private const float WordY = 28f, WordHeight = 104f, TitleY = -48f, TitleHeight = 54f, SlideSeconds = 0.35f, SlideDrop = 340f, FlashShare = 0.85f;
        private const int WordFont = 96, TitleFont = 38;

        private readonly GameObject _root;
        private readonly RectTransform _rect;
        private readonly ClubCrest _crest;
        private readonly Text _word, _title;
        private readonly Image _top, _bottom, _flash;
        private float _shown;

        /// <summary>Crea los elementos (ocultos).</summary>
        /// <param name="parent">Área de diseño del lienzo del partido.</param>
        public ChampionCard(Transform parent)
        {
            _flash = UiKit.Panel(parent, "Destello", UiKit.Reference * 0.5f, UiKit.FullScreenSize, Color.clear);
            _flash.raycastTarget = false;
            _flash.gameObject.SetActive(false);
            _root = new GameObject("CartelDeCampeon", typeof(RectTransform));
            _root.transform.SetParent(parent, false);
            _rect = (RectTransform)_root.transform;
            _rect.anchorMin = _rect.anchorMax = Vector2.zero;
            _rect.pivot = Vector2.zero;
            _rect.sizeDelta = UiKit.Reference;
            Transform r = _root.transform;
            float left = CenterX - Width * 0.5f, wide = Width - TextInset - CrestInset * 0.25f, middle = left + TextInset + wide * 0.5f;
            UiKit.Panel(r, "Fondo", new Vector2(CenterX, CenterY), new Vector2(Width, Height), Dim);
            _top = UiKit.Panel(r, "FranjaDeArriba", new Vector2(CenterX, CenterY + (Height - StripeHeight) * 0.5f), new Vector2(Width, StripeHeight), Color.white);
            _bottom = UiKit.Panel(r, "FranjaDeAbajo", new Vector2(CenterX, CenterY - (Height - StripeHeight) * 0.5f), new Vector2(Width, StripeHeight), Color.white);
            _crest = new ClubCrest(r, new Vector2(left + CrestInset, CenterY), CrestSize);
            _word = UiKit.Label(r, "Campeon", new Vector2(middle, CenterY + WordY), new Vector2(wide, WordHeight), string.Empty, WordFont, Gold, TextAnchor.MiddleCenter);
            _word.font = UiArt.Title;
            _title = UiKit.Label(r, "Titulo", new Vector2(middle, CenterY + TitleY), new Vector2(wide, TitleHeight), string.Empty, TitleFont, Soft, TextAnchor.MiddleCenter);
            _root.SetActive(false);
        }

        /// <summary>Prepara el cartel (sigue oculto).</summary>
        /// <param name="team">Club campeón.</param>
        /// <param name="kit">Su camiseta.</param>
        /// <param name="title">Título ganado.</param>
        public void Set(TeamDefinition team, KitColors kit, string title)
        {
            _crest.Set(team);
            _word.text = Locale.Get("champion.word");
            _title.text = CareerText.Format("champion.title", team.Name.ToUpperInvariant(), title.ToUpperInvariant());
            UiKit.FitToBox(_title);
            _top.color = kit.Shirt;
            _bottom.color = ChampionStage.Contrast(kit);
            _shown = 0f;
        }

        /// <summary>Muestra u oculta el cartel, que entra desde abajo, y dibuja el destello.</summary>
        /// <param name="show">Tiene que verse.</param>
        /// <param name="flash">Destello de las cámaras (0 a 1).</param>
        /// <param name="deltaTime">Segundos.</param>
        public void Update(bool show, float flash, float deltaTime)
        {
            _shown = Mathf.MoveTowards(_shown, show ? 1f : 0f, deltaTime / SlideSeconds);
            if (_root.activeSelf != _shown > 0f)
            {
                _root.SetActive(_shown > 0f);
            }

            float up = 1f - _shown;
            _rect.anchoredPosition = new Vector2(0f, -SlideDrop * up * up);
            bool lit = flash > 0f;
            if (_flash.gameObject.activeSelf != lit)
            {
                _flash.gameObject.SetActive(lit);
            }

            if (lit)
            {
                _flash.color = new Color(1f, 1f, 1f, flash * flash * FlashShare);
            }
        }

        /// <summary>Oculta todo ya.</summary>
        public void Hide()
        {
            _shown = 0f;
            _root.SetActive(false);
            _flash.gameObject.SetActive(false);
        }
    }
}
