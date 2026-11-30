using Football.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Vista previa plana de una camiseta con el sponsor estampado en el pecho: la camiseta de <see cref="KitPreview"/> (escalada) y encima el texto en color plano de alto contraste;
    /// si la camiseta tiene bastones verticales, el texto va sobre un recuadro liso de esquinas rectas del color base (<see cref="KitRenderer.ChestPrintOf"/>). Sin texto, el pecho queda vacío.
    /// </summary>
    public sealed class SponsorShirt
    {
        private const float ChestY = 28f;                       // el sponsor va en el centro del pecho, debajo del escudo (respecto del centro de la camiseta de KitPreview, sin escalar)
        private const float PlateWidth = 116f, PlateHeight = 34f, TextWidth = 108f; // el nombre largo baja a dos renglones dentro del recuadro
        private const int FontSize = 13, MinFontSize = 6;

        private readonly KitPreview _shirt;
        private readonly GameObject _root;
        private readonly Image _plate;
        private readonly Text _text;

        /// <summary>Crea la vista previa.</summary>
        /// <param name="parent">Padre (coordenadas desde su esquina inferior izquierda).</param>
        /// <param name="center">Centro.</param>
        /// <param name="scale">Escala (la camiseta mide unos 130 × 190 sin escalar).</param>
        public SponsorShirt(Transform parent, Vector2 center, float scale)
        {
            var go = new GameObject("CamisetaSponsor", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            _root = go;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = center;
            rect.sizeDelta = Vector2.zero;
            rect.localScale = new Vector3(scale, scale, 1f);
            _shirt = new KitPreview(go.transform, Vector2.zero);
            _plate = UiKit.Panel(go.transform, "Recuadro", new Vector2(0f, ChestY), new Vector2(PlateWidth, PlateHeight), Color.white);
            _text = UiKit.Label(go.transform, "TextoPecho", new Vector2(0f, ChestY), new Vector2(TextWidth, PlateHeight), string.Empty, FontSize, Color.white);
            _text.fontStyle = FontStyle.Bold;
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _text.verticalOverflow = VerticalWrapMode.Truncate;
            _text.resizeTextForBestFit = true; // el texto se achica hasta entrar en el pecho: nunca sobresale de la camiseta
            _text.resizeTextMinSize = MinFontSize;
            _text.resizeTextMaxSize = FontSize;
        }

        /// <summary>Objeto raíz (para mostrarlo u ocultarlo).</summary>
        public GameObject Root => _root;

        /// <summary>Muestra una camiseta con (o sin) texto en el pecho.</summary>
        /// <param name="colors">Colores y diseño.</param>
        /// <param name="kit">Equipación con el texto del sponsor (<see cref="KitData.shirtText"/>).</param>
        /// <param name="team">Club, para el escudo del pecho (null = sin escudo).</param>
        public void Set(KitColors colors, KitData kit, TeamDefinition team = null)
        {
            _shirt.Set(colors, team);
            KitRenderer.ChestPrint print = KitRenderer.ChestPrintOf(kit);
            _plate.gameObject.SetActive(print.HasPlate);
            _plate.color = print.PlateColor;
            _text.gameObject.SetActive(print.Text.Length > 0);
            _text.text = print.Text;
            _text.color = print.TextColor;
        }
    }
}
