using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Un icono suelto de <see cref="TileIconKind"/> dibujado con rectángulos y círculos (el mismo de las baldosas del menú), para usarlo en cualquier pantalla.
    /// Las piezas «recortadas» se pintan con el color de fondo que se indique. Se crea una vez y no reserva memoria después.
    /// </summary>
    public sealed class IconView
    {
        private readonly Image[] _piece = new Image[TileIcons.MaxShapes];
        private readonly Transform _group;
        private IconShape[] _shapes = new IconShape[0];

        /// <summary>Crea el icono (oculto hasta darle un tipo con <see cref="Set"/>).</summary>
        /// <param name="parent">Dónde se dibuja (área de diseño).</param>
        /// <param name="name">Nombre del grupo.</param>
        /// <param name="center">Centro (unidades del área de diseño).</param>
        /// <param name="size">Lado del cuadro del icono.</param>
        public IconView(Transform parent, string name, Vector2 center, float size)
        {
            _group = CareerPage.CreateGroup(parent, name);
            var rect = (RectTransform)_group;
            rect.anchoredPosition = center - UiKit.Reference * 0.5f;   // el grupo mide como el área: se corre para que su centro caiga en el punto pedido
            Center = center;
            Size = size;
            for (int i = 0; i < _piece.Length; i++)
            {
                _piece[i] = UiKit.Panel(_group, "Pieza" + i, UiKit.Reference * 0.5f, Vector2.one, Color.white);
                _piece[i].gameObject.SetActive(false);
            }
        }

        /// <summary>Centro del icono.</summary>
        public Vector2 Center { get; }

        /// <summary>Lado del cuadro.</summary>
        public float Size { get; }

        /// <summary>Elige el dibujo y los colores.</summary>
        /// <param name="kind">Icono.</param>
        /// <param name="ink">Color de las piezas.</param>
        /// <param name="cut">Color del fondo, para las piezas recortadas.</param>
        public void Set(TileIconKind kind, Color ink, Color cut)
        {
            _shapes = TileIcons.Shapes(kind);
            float scale = Size / 100f;
            for (int i = 0; i < _piece.Length; i++)
            {
                bool used = i < _shapes.Length;
                _piece[i].gameObject.SetActive(used);
                if (!used)
                {
                    continue;
                }

                IconShape sh = _shapes[i];
                RectTransform rect = _piece[i].rectTransform;
                rect.anchoredPosition = UiKit.Reference * 0.5f + new Vector2(sh.X, sh.Y) * scale;
                rect.sizeDelta = new Vector2(sh.W, sh.H) * scale;
                rect.localRotation = Quaternion.Euler(0f, 0f, sh.Rotation);
                _piece[i].sprite = sh.Circle ? UiKit.CircleSprite : null;
                _piece[i].color = sh.Cut ? cut : ink;
            }
        }
    }
}
