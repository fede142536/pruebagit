using UnityEngine;
using UnityEngine.UI;
using Football.Core.Data;

namespace Football.Game
{
    /// <summary>
    /// Cartel del partido de las transmisiones: una franja baja con el escudo y el nombre de cada club, la «V» en el medio y el estadio abajo. Aparece con el recibimiento de la
    /// popular. Se crea una vez y se muestra o se oculta; solo presenta, no toca el motor. Va al pie de la pantalla, donde no tapa nada.
    /// </summary>
    public sealed class MatchupCard
    {
        private static readonly Color Dim = new Color(0.04f, 0.06f, 0.09f, 0.9f), VenueDim = new Color(0.02f, 0.03f, 0.05f, 0.9f), Soft = new Color(0.8f, 0.88f, 0.92f), Middle = new Color(0.95f, 0.96f, 0.98f);
        private static readonly Color CutColor = new Color(0.06f, 0.09f, 0.12f, 1f), Ink = new Color(0.05f, 0.07f, 0.1f);
        private const float CenterX = 960f, CenterY = 176f, Width = 1240f, Height = 104f, VersusWidth = 92f, StripeWidth = 14f;
        private const float CrestSize = 128f, CrestInset = 96f, NameInset = 175f, NameGap = 24f, VenueY = 100f, RefereeY = 52f, VenueHeight = 44f, VenueWidth = 560f, RefereeWidth = 960f, IconSize = 30f, IconInset = 34f;

        private readonly GameObject _root, _venueGroup;
        private readonly ClubCrest _left, _right;
        private readonly Text _leftName, _rightName, _venue, _referee;
        private readonly Image _refereeBack;
        private readonly Image _leftStripe, _rightStripe;

        /// <summary>Hay un cartel visible.</summary>
        public bool Visible => _root.activeSelf;

        /// <summary>Crea los elementos (ocultos).</summary>
        /// <param name="parent">Área de diseño del lienzo del partido.</param>
        public MatchupCard(Transform parent)
        {
            _root = Group(parent, "CartelDelPartido");
            Transform r = _root.transform;
            float left = CenterX - Width * 0.5f, right = CenterX + Width * 0.5f, nameWidth = Width * 0.5f - NameInset - VersusWidth * 0.5f - NameGap;
            UiKit.Panel(r, "Fondo", new Vector2(CenterX, CenterY), new Vector2(Width, Height), Dim);
            _leftStripe = UiKit.Panel(r, "FranjaLocal", new Vector2(left + StripeWidth * 0.5f, CenterY), new Vector2(StripeWidth, Height), Color.white);
            _rightStripe = UiKit.Panel(r, "FranjaVisitante", new Vector2(right - StripeWidth * 0.5f, CenterY), new Vector2(StripeWidth, Height), Color.white);
            UiKit.Panel(r, "Centro", new Vector2(CenterX, CenterY), new Vector2(VersusWidth, Height), Middle);
            UiKit.Label(r, "Versus", new Vector2(CenterX, CenterY), new Vector2(VersusWidth, Height), "V", 54, Ink, TextAnchor.MiddleCenter);
            _left = new ClubCrest(r, new Vector2(left + CrestInset, CenterY), CrestSize);
            _right = new ClubCrest(r, new Vector2(right - CrestInset, CenterY), CrestSize);
            _leftName = UiKit.Label(r, "Local", new Vector2(left + NameInset + nameWidth * 0.5f, CenterY), new Vector2(nameWidth, Height), string.Empty, 44, Color.white, TextAnchor.MiddleCenter);
            _rightName = UiKit.Label(r, "Visitante", new Vector2(right - NameInset - nameWidth * 0.5f, CenterY), new Vector2(nameWidth, Height), string.Empty, 44, Color.white, TextAnchor.MiddleCenter);
            _venueGroup = Group(r, "Sede");
            Transform v = _venueGroup.transform;
            UiKit.Panel(v, "FondoEstadio", new Vector2(CenterX, VenueY), new Vector2(VenueWidth, VenueHeight), VenueDim);
            new IconView(v, "IconoEstadio", new Vector2(CenterX - VenueWidth * 0.5f + IconInset, VenueY), IconSize).Set(TileIconKind.Stadium, Soft, CutColor);
            _venue = UiKit.Label(v, "Estadio", new Vector2(CenterX + IconInset * 0.5f, VenueY), new Vector2(VenueWidth - IconInset * 2f, VenueHeight), string.Empty, 28, Soft, TextAnchor.MiddleCenter);
            _refereeBack = UiKit.Panel(r, "FondoArbitro", new Vector2(CenterX, RefereeY), new Vector2(RefereeWidth, VenueHeight), VenueDim);
            _referee = UiKit.Label(r, "Arbitro", new Vector2(CenterX, RefereeY), new Vector2(RefereeWidth - 24f, VenueHeight), string.Empty, 27, Soft, TextAnchor.MiddleCenter);
            _root.SetActive(false);
        }

        private static GameObject Group(Transform parent, string name)
        {
            var group = new GameObject(name, typeof(RectTransform));
            group.transform.SetParent(parent, false);
            var rect = (RectTransform)group.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = UiKit.Reference;
            return group;
        }

        /// <summary>Muestra el cartel con los dos clubes (el dueño de casa a la izquierda).</summary>
        /// <param name="home">Club local.</param>
        /// <param name="away">Club visitante.</param>
        /// <param name="homeColor">Color del local.</param>
        /// <param name="awayColor">Color del visitante.</param>
        /// <param name="venue">Nombre del estadio (nulo o vacío si no se conoce).</param>
        /// <param name="referee">Quién dirige y cómo (nulo o vacío si no se sabe).</param>
        public void Show(TeamDefinition home, TeamDefinition away, Color homeColor, Color awayColor, string venue = null, string referee = null)
        {
            if (!_root.activeSelf)
            {
                _left.Set(home);
                _right.Set(away);
                _leftName.text = home.Name.ToUpperInvariant();
                _rightName.text = away.Name.ToUpperInvariant();
                _leftStripe.color = homeColor;
                _rightStripe.color = awayColor;
                bool named = !string.IsNullOrEmpty(venue);
                _venue.text = named ? venue.ToUpperInvariant() : string.Empty;
                _venueGroup.SetActive(named);
                bool officiated = !string.IsNullOrEmpty(referee);
                _referee.text = officiated ? referee : string.Empty;
                UiKit.FitToBox(_referee);
                _referee.gameObject.SetActive(officiated);
                _refereeBack.gameObject.SetActive(officiated);
                _root.SetActive(true);
            }
        }

        /// <summary>Oculta el cartel.</summary>
        public void Hide()
        {
            if (_root.activeSelf)
            {
                _root.SetActive(false);
            }
        }
    }
}
