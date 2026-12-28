using System;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Cuadro para elegir una opción de una lista larga (una liga, un club, un puesto): todas a la vista en una grilla de botones grandes, con páginas si no entran.
    /// Un toque elige y lo cierra.
    /// </summary>
    public sealed class PickerDialog
    {
        private const int Columns = 3, Rows = 9, PageSize = Columns * Rows;
        private const float CenterX = 960f, CenterY = 545f, Width = 1560f, Height = 960f, StepX = 498f, StepY = 80f, Top = 872f, CellWidth = 484f, CellHeight = 70f;
        private readonly GameObject _root;
        private readonly Text _title, _page;
        private readonly UiButton[] _cell = new UiButton[PageSize];
        private readonly UiButton _prev, _next, _cancel;
        private string[] _options = Array.Empty<string>();
        private Action<int> _chosen;
        private int _offset, _picked;

        /// <summary>Está abierto.</summary>
        public bool Visible => _root.activeSelf;

        /// <summary>Crea el cuadro (oculto).</summary>
        /// <param name="parent">Área de diseño de la carrera.</param>
        public PickerDialog(Transform parent)
        {
            Transform p = CareerPage.CreateGroup(parent, "Elegir");
            _root = p.gameObject;
            UiKit.Panel(p, "Velo", UiKit.Reference * 0.5f, UiKit.FullScreenSize, new Color(0f, 0f, 0f, 0.78f));
            UiTheme.FrameEdge(UiTheme.Frame(p, "Tarjeta", new Vector2(CenterX, CenterY), new Vector2(Width, Height))).color = UiTheme.Accent;
            _title = UiKit.Label(p, "Titulo", new Vector2(CenterX, 965f), new Vector2(1460f, 64f), string.Empty, 38, UiTheme.Text);
            for (int i = 0; i < PageSize; i++)
            {
                var at = new Vector2(CenterX + (i % Columns - (Columns - 1) * 0.5f) * StepX, Top - i / Columns * StepY);
                _cell[i] = UiKit.Button(p, "Opcion" + i, at, new Vector2(CellWidth, CellHeight), string.Empty, 28, UiTheme.Button);
            }

            _prev = UiKit.Button(p, "Anterior", new Vector2(300f, 125f), new Vector2(120f, 80f), "<", 34, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(460f, 125f), new Vector2(190f, 60f), string.Empty, 27, UiTheme.TextDim);
            _next = UiKit.Button(p, "Siguiente", new Vector2(620f, 125f), new Vector2(120f, 80f), ">", 34, UiTheme.Button);
            _cancel = UiKit.Button(p, "Cancelar", new Vector2(CenterX, 125f), new Vector2(480f, 80f), Locale.Get("shirt.cancel"), 30, UiTheme.Button);
            _root.SetActive(false);
        }

        /// <summary>Muestra las opciones.</summary>
        /// <param name="title">Título.</param>
        /// <param name="options">Textos, en orden.</param>
        /// <param name="picked">La elegida ahora (se ve marcada y se abre en su página).</param>
        /// <param name="chosen">Qué hacer con la que se toque.</param>
        public void Show(string title, string[] options, int picked, Action<int> chosen)
        {
            _options = options;
            _picked = picked;
            _chosen = chosen;
            _offset = Mathf.Max(0, picked) / PageSize * PageSize;
            _title.text = title;
            Refresh();
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
        }

        private void Refresh()
        {
            for (int i = 0; i < PageSize; i++)
            {
                int at = _offset + i;
                _cell[i].SetVisible(at < _options.Length);
                if (at < _options.Length)
                {
                    _cell[i].Label.text = _options[at];
                    _cell[i].Background.color = at == _picked ? UiTheme.AccentDark : UiTheme.Button;
                }
            }

            int pages = (_options.Length + PageSize - 1) / PageSize;
            _prev.SetVisible(pages > 1);
            _next.SetVisible(pages > 1);
            _page.text = pages > 1 ? CareerText.Format("career.page", _offset / PageSize + 1, pages) : string.Empty;
        }

        /// <summary>Atiende un toque (siempre se lo queda: el cuadro es modal).</summary>
        /// <param name="p">Punto.</param>
        public void Tap(Vector2 p)
        {
            for (int i = 0; i < PageSize; i++)
            {
                if (_cell[i].Contains(p))
                {
                    Hide();
                    _chosen?.Invoke(_offset + i);
                    return;
                }
            }

            if (_prev.Contains(p))
            {
                _offset = Mathf.Max(0, _offset - PageSize);
                Refresh();
            }
            else if (_next.Contains(p))
            {
                _offset = _offset + PageSize < _options.Length ? _offset + PageSize : _offset;
                Refresh();
            }
            else if (_cancel.Contains(p) || Mathf.Abs(p.x - CenterX) > Width * 0.5f || Mathf.Abs(p.y - CenterY) > Height * 0.5f)
            {
                Hide();
            }
        }

        /// <summary>Lo cierra sin elegir nada.</summary>
        public void Hide() => _root.SetActive(false);
    }
}
