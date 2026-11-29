using System.Collections.Generic;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Orden de los pateadores de penales del club (para las eliminatorias que se definen por tanda): los cinco primeros son los designados
    /// y los demás patean en ese orden si sigue el empate después de los cinco disparos por equipo. El orden vale para los jugadores que
    /// estén en la cancha al final del partido; los que no estén se saltean. Sin lógica de juego: la guarda <see cref="CareerSession"/>.
    /// </summary>
    public sealed class CareerPenaltiesScreen : CareerPage
    {
        private const int Rows = 12;
        private const float GridLeft = 80f;
        private const int Designated = 5;
        private static readonly float[] Widths = { 60f, 300f, 70f, 110f, 110f, 120f };
        private static readonly float[] Centres = BuildCentres();

        private static float[] BuildCentres()
        {
            var centres = new float[Widths.Length];
            float x = GridLeft;
            for (int i = 0; i < Widths.Length; i++)
            {
                centres[i] = x + Widths[i] / 2f;
                x += Widths[i];
            }

            return centres;
        }

        private readonly TextGrid _grid;
        private readonly UiButton _back, _up, _down, _auto, _pagePrev, _pageNext;
        private readonly Text _title, _hint, _page;
        private List<int> _order = new List<int>();
        private int _offset, _selected = -1;

        /// <summary>Crea la pantalla (oculta).</summary>
        public CareerPenaltiesScreen(Transform root, ICareerHost host) : base(root, "Penales", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            _title = UiKit.Label(p, "Titulo", new Vector2(520f, 940f), new Vector2(880f, 50f), Locale.Get("penalties.title"), 36, UiTheme.Accent, TextAnchor.MiddleLeft);
            _grid = new TextGrid(p, "Pateadores", new Vector2(GridLeft, 860f), 56f, Centres, Widths, Rows + 1, 21);
            _pagePrev = UiKit.Button(p, "PaginaAnterior", new Vector2(220f, 120f), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _pageNext = UiKit.Button(p, "PaginaSiguiente", new Vector2(600f, 120f), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(410f, 120f), new Vector2(240f, 56f), string.Empty, 22, UiTheme.TextDim);
            UiKit.Panel(p, "Detalle", new Vector2(1445f, 540f), new Vector2(740f, 700f), new Color(0f, 0f, 0f, 0.28f));
            _up = UiKit.Button(p, "Subir", new Vector2(1445f, 780f), new Vector2(560f, 76f), Locale.Get("penalties.up"), 28, UiTheme.AccentDark);
            _down = UiKit.Button(p, "Bajar", new Vector2(1445f, 680f), new Vector2(560f, 76f), Locale.Get("penalties.down"), 28, UiTheme.AccentDark);
            _auto = UiKit.Button(p, "Auto", new Vector2(1445f, 580f), new Vector2(560f, 76f), Locale.Get("penalties.auto"), 28, UiTheme.Button);
            _hint = UiKit.Label(p, "Ayuda", new Vector2(1445f, 360f), new Vector2(680f, 300f), Locale.Get("penalties.hint"), 21, UiTheme.TextDim);
            _hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            _back = UiKit.Button(p, "Volver", new Vector2(1550f, 120f), new Vector2(300f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible)
            {
                _offset = 0;
                _selected = -1;
            }

            base.SetVisible(visible);
        }

        private static string Name(Player p) => (p.FirstName + " " + p.LastName).Trim();

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            _order = Session.EffectivePenaltyOrder();
            _selected = _selected >= _order.Count ? -1 : _selected;
            _grid.Clear();
            _grid.SetRow(0, "#", Locale.Get("career.col.name"), Locale.Get("career.col.pos"), Locale.Get("penalties.col.finishing"), Locale.Get("penalties.col.composure"),
                Locale.Get("penalties.col.quality"));
            for (int k = 0; k < Rows && _offset + k < _order.Count; k++)
            {
                int index = _offset + k;
                Player pl = Data.Players[_order[index]];
                int row = k + 1;
                _grid.SetRow(row, CareerText.Num(index + 1), CareerText.Fit(Name(pl), 22), PlayerLabels.Code(pl.Position), CareerText.Num(pl.Attributes[AttributeId.Finishing]),
                    CareerText.Num(pl.Attributes[AttributeId.Composure]), CareerText.Num(Mathf.RoundToInt(CareerSession.TakerQuality(pl) * 100f)));
                _grid.SetColor(row, 0, index < Designated ? StatusColors.Good : UiTheme.TextDim);
                _grid.Highlight(row, index == _selected);
            }

            int pages = Mathf.Max(1, (_order.Count + Rows - 1) / Rows);
            _page.text = CareerText.Format("career.page", _offset / Rows + 1, pages);
            _pagePrev.SetVisible(pages > 1);
            _pageNext.SetVisible(pages > 1);
            _up.SetVisible(_selected > 0);
            _down.SetVisible(_selected >= 0 && _selected < _order.Count - 1);
            _auto.Background.color = Session.PenaltyOrder.Count == 0 ? UiTheme.Selected : UiTheme.Button;
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p)) { Host.Open(CareerSection.Lineup); return; }
            if (_auto.Contains(p)) { Session.SetPenaltyOrder(new int[0]); _selected = -1; Host.SetStatus(Locale.Get("penalties.auto_done")); }
            else if (_pagePrev.Contains(p) && _offset >= Rows) { _offset -= Rows; _selected = -1; }
            else if (_pageNext.Contains(p) && _offset + Rows < _order.Count) { _offset += Rows; _selected = -1; }
            else if (_up.Root.activeSelf && _up.Contains(p) && _selected > 0) { Move(-1); }
            else if (_down.Root.activeSelf && _down.Contains(p) && _selected >= 0 && _selected < _order.Count - 1) { Move(1); }
            else
            {
                int row = _grid.RowAt(p) - 1;
                if (row >= 0 && _offset + row < _order.Count)
                {
                    _selected = _offset + row;
                }
            }

            Refresh();
        }

        private void Move(int direction)
        {
            List<int> order = new List<int>(_order);
            int other = _selected + direction;
            int id = order[_selected];
            order[_selected] = order[other];
            order[other] = id;
            Session.SetPenaltyOrder(order); // queda guardado el orden completo: lo elegido deja de ser automático
            _selected = other;
            Host.SetStatus(Locale.Get("penalties.saved"));
        }
    }
}
