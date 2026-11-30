using Football.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Camiseta de un club en pantalla: la foto real si el usuario la puso en <c>Assets/MisCamisetas</c> (<see cref="KitPhotoLibrary"/>) y, si no hay, la camiseta plana con los
    /// colores y el diseño del archivo de equipos (<see cref="KitPreview"/>). Se crea una vez y se actualiza con <see cref="Set"/>. Con un recuadro opcional para marcar la elegida.
    /// </summary>
    public sealed class KitView
    {
        /// <summary>Mostrar la foto real de la camiseta si existe (apagado por pedido del usuario: se ve la camiseta digital del juego, la misma que usan los jugadores).</summary>
        public static bool UsePhotos = false;

        private readonly GameObject _root, _flat;
        private readonly RectTransform _photoRect;
        private readonly RawImage _photo;
        private readonly Image _frame;
        private readonly KitPreview _preview;
        private readonly Vector2 _size;
        private const float PreviewWidth = 200f, PreviewHeight = 240f; // lo que ocupa KitPreview sin escalar (mangas incluidas)

        /// <summary>Crea la vista.</summary>
        /// <param name="parent">Padre (coordenadas desde su esquina inferior izquierda).</param>
        /// <param name="center">Centro.</param>
        /// <param name="size">Alto y ancho máximos de la foto.</param>
        public KitView(Transform parent, Vector2 center, Vector2 size)
        {
            _size = size;
            _root = new GameObject("Camiseta", typeof(RectTransform));
            _root.transform.SetParent(parent, false);
            var rect = (RectTransform)_root.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = center;
            _frame = UiKit.Panel(_root.transform, "Marco", size * 0.5f, size + new Vector2(10f, 10f), UiTheme.Accent);
            _frame.gameObject.SetActive(false);

            var photoObject = new GameObject("Foto", typeof(RectTransform));
            photoObject.transform.SetParent(_root.transform, false);
            _photoRect = (RectTransform)photoObject.transform;
            _photoRect.anchorMin = _photoRect.anchorMax = Vector2.zero;
            _photoRect.pivot = new Vector2(0.5f, 0.5f);
            _photoRect.anchoredPosition = size * 0.5f;
            _photo = photoObject.AddComponent<RawImage>();
            _photo.raycastTarget = false;
            _photo.gameObject.SetActive(false);

            _flat = new GameObject("Plana", typeof(RectTransform));
            _flat.transform.SetParent(_root.transform, false);
            var flatRect = (RectTransform)_flat.transform;
            flatRect.anchorMin = flatRect.anchorMax = Vector2.zero;
            flatRect.sizeDelta = Vector2.zero;
            flatRect.anchoredPosition = size * 0.5f;
            flatRect.localScale = Vector3.one * Mathf.Min(size.x / PreviewWidth, size.y / PreviewHeight); // la camiseta digital se escala al recuadro
            _preview = new KitPreview(_flat.transform, Vector2.zero);
        }

        /// <summary>Objeto raíz (para mostrarlo u ocultarlo).</summary>
        public GameObject Root => _root;

        /// <summary>Hay una foto real de la camiseta que se está mostrando.</summary>
        public bool HasPhoto => _photo.gameObject.activeSelf;

        /// <summary>Muestra la camiseta de un club.</summary>
        /// <param name="team">Club.</param>
        /// <param name="away">Verdadero para la segunda equipación.</param>
        public void Set(TeamDefinition team, bool away)
        {
            Texture texture = team != null && UsePhotos ? KitPhotoLibrary.Find(team, away) : null;
            _photo.gameObject.SetActive(texture != null);
            _flat.SetActive(texture == null);
            if (texture != null)
            {
                _photo.texture = texture;
                float aspect = texture.height > 0 ? (float)texture.width / texture.height : 1f;
                _photoRect.sizeDelta = aspect >= _size.x / _size.y ? new Vector2(_size.x, _size.x / aspect) : new Vector2(_size.y * aspect, _size.y);
            }
            else if (team != null)
            {
                _preview.Set(KitColors.From(away ? team.Away : team.Home), team);
            }
        }

        /// <summary>Marca la camiseta como elegida (recuadro de color).</summary>
        /// <param name="selected">Verdadero si está elegida.</param>
        public void Highlight(bool selected) => _frame.gameObject.SetActive(selected);

        /// <summary>El punto cae sobre la camiseta (para los toques).</summary>
        /// <param name="p">Punto en coordenadas del diseño.</param>
        public bool Contains(Vector2 p)
        {
            var rect = (RectTransform)_root.transform;
            Vector2 c = rect.anchoredPosition;
            return Mathf.Abs(p.x - c.x) <= _size.x * 0.5f && Mathf.Abs(p.y - c.y) <= _size.y * 0.5f && _root.activeSelf;
        }
    }
}
