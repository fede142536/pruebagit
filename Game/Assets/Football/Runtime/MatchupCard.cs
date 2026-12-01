using UnityEngine;
using UnityEngine.UI;
using Football.Core.Data;

namespace Football.Game
{
    /// <summary>
    /// Cartel del partido de las transmisiones (escudo, nombre, «V», nombre, escudo) que aparece mientras los equipos salen del túnel. Se crea una vez y se muestra o
    /// se oculta; solo presenta, no toca el motor.
    /// </summary>
    public sealed class MatchupCard
    {
        private static readonly Color Dim = new Color(0.04f, 0.06f, 0.09f, 0.82f);
        private static readonly Color Accent = new Color(0.3f, 0.75f, 1f);
        private const float CenterX = 960f, CenterY = 800f, Width = 1180f, Height = 250f, CrestSize = 150f, CrestOffset = 470f, NameOffset = 215f, NameWidth = 330f;

        private readonly GameObject _root;
        private readonly ClubCrest _left, _right;
        private readonly Text _leftName, _rightName, _versus, _venue;

        /// <summary>Hay un cartel visible.</summary>
        public bool Visible => _root.activeSelf;

        /// <summary>Crea los elementos (ocultos).</summary>
        /// <param name="parent">Área de diseño del lienzo del partido.</param>
        public MatchupCard(Transform parent)
        {
            _root = new GameObject("CartelDelPartido", typeof(RectTransform));
            _root.transform.SetParent(parent, false);
            var rect = (RectTransform)_root.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = UiKit.Reference;
            Transform r = _root.transform;
            UiKit.Panel(r, "Fondo", new Vector2(CenterX, CenterY), new Vector2(Width, Height), Dim);
            UiKit.Panel(r, "Franja", new Vector2(CenterX, CenterY - Height * 0.5f + 5f), new Vector2(Width, 10f), Accent);
            _left = new ClubCrest(r, new Vector2(CenterX - CrestOffset, CenterY), CrestSize);
            _right = new ClubCrest(r, new Vector2(CenterX + CrestOffset, CenterY), CrestSize);
            _leftName = UiKit.Label(r, "Local", new Vector2(CenterX - NameOffset, CenterY), new Vector2(NameWidth, 120f), string.Empty, 44, Color.white, TextAnchor.MiddleCenter);
            _rightName = UiKit.Label(r, "Visitante", new Vector2(CenterX + NameOffset, CenterY), new Vector2(NameWidth, 120f), string.Empty, 44, Color.white, TextAnchor.MiddleCenter);
            _versus = UiKit.Label(r, "Versus", new Vector2(CenterX, CenterY + 20f), new Vector2(120f, 120f), "V", 72, Accent, TextAnchor.MiddleCenter);
            _venue = UiKit.Label(r, "Estadio", new Vector2(CenterX, CenterY - Height * 0.5f + 34f), new Vector2(Width - 200f, 44f), string.Empty, 30, new Color(0.8f, 0.9f, 0.85f), TextAnchor.MiddleCenter);
            _root.SetActive(false);
        }

        /// <summary>Muestra el cartel con los dos clubes (el dueño de casa a la izquierda).</summary>
        /// <param name="home">Club local.</param>
        /// <param name="away">Club visitante.</param>
        /// <param name="venue">Nombre del estadio (nulo o vacío si no se conoce).</param>
        public void Show(TeamDefinition home, TeamDefinition away, string venue = null)
        {
            if (!_root.activeSelf)
            {
                _left.Set(home);
                _right.Set(away);
                _leftName.text = home.Name.ToUpperInvariant();
                _rightName.text = away.Name.ToUpperInvariant();
                _venue.text = string.IsNullOrEmpty(venue) ? string.Empty : venue.ToUpperInvariant();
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
