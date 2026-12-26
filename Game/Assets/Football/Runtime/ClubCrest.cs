using Football.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Escudo de un club en la interfaz: el de fantasía que dibuja <see cref="CrestArt"/> con el diseño y los colores de la camiseta titular y las siglas en la cinta, o la imagen que puso
    /// el usuario (<see cref="CrestLibrary"/>). No reproduce ningún escudo real por su cuenta (D-12). Se crea una vez y se cambia con <see cref="Set"/>.
    /// </summary>
    public sealed class ClubCrest
    {
        private const float MinInitialsSize = 40f; // más chico, las siglas son una mancha: va el escudo sin cinta
        private const float LetterShare = 0.2f;
        private const int MinLetter = 10;

        private readonly RectTransform _root;
        private readonly RawImage _image;
        private readonly Text _initials;
        private readonly float _size;

        /// <summary>Crea el escudo centrado en un punto.</summary>
        /// <param name="parent">Padre (coordenadas desde su esquina inferior izquierda).</param>
        /// <param name="center">Centro.</param>
        /// <param name="size">Alto del escudo.</param>
        public ClubCrest(Transform parent, Vector2 center, float size)
        {
            _size = size;
            float width = size * CrestArt.Aspect;
            var go = new GameObject("Escudo", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            _root = (RectTransform)go.transform;
            Place(_root, center, new Vector2(width, size));

            var picture = new GameObject("Dibujo", typeof(RectTransform));
            picture.transform.SetParent(_root, false);
            Place((RectTransform)picture.transform, new Vector2(width * 0.5f, size * 0.5f), new Vector2(width, size));
            _image = picture.AddComponent<RawImage>();
            _image.raycastTarget = false;

            _initials = UiKit.Label(_root, "Siglas", new Vector2(width * 0.5f, size * CrestArt.RibbonY), new Vector2(width, size * 0.3f), string.Empty,
                Mathf.Max(MinLetter, Mathf.RoundToInt(size * LetterShare)), Color.white);
            _initials.fontStyle = FontStyle.Bold;
        }

        /// <summary>Raíz del escudo (para moverlo u ocultarlo).</summary>
        public RectTransform Root => _root;

        /// <summary>Muestra el escudo de un club.</summary>
        /// <param name="team">Club.</param>
        public void Set(TeamDefinition team)
        {
            Texture real = CrestLibrary.Find(team);
            bool letters = real == null && _size >= MinInitialsSize;
            _image.texture = real != null ? real : CrestArt.Image(KitColors.From(team.Home), _size, letters);
            _image.rectTransform.sizeDelta = new Vector2(real != null ? _size : _size * CrestArt.Aspect, _size); // las imágenes del usuario son cuadradas
            _initials.gameObject.SetActive(letters);
            _initials.text = letters ? Initials(team) : string.Empty;
        }

        /// <summary>Muestra u oculta el escudo.</summary>
        /// <param name="visible">Verdadero para mostrarlo.</param>
        public void SetVisible(bool visible) => _root.gameObject.SetActive(visible);

        /// <summary>Siglas del club: su abreviatura del archivo, o las iniciales de su nombre (máximo 3 letras).</summary>
        /// <param name="team">Club.</param>
        public static string Initials(TeamDefinition team)
        {
            if (!string.IsNullOrEmpty(team.ShortName) && team.ShortName.Length <= 4)
            {
                return team.ShortName.ToUpperInvariant();
            }

            string[] words = (team.Name ?? "?").Split(' ');
            string result = string.Empty;
            foreach (string w in words)
            {
                if (w.Length > 2 && char.IsLetter(w[0]) && result.Length < 3)
                {
                    result += char.ToUpperInvariant(w[0]);
                }
            }

            return result.Length > 0 ? result : "?";
        }

        private static void Place(RectTransform rect, Vector2 center, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = center;
        }
    }
}
