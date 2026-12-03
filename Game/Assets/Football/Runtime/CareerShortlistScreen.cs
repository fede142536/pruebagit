using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Lista de ojeo: los jugadores que el usuario sigue (se agregan desde el mercado). Muestra su situación (en su club, contrato por vencer, libre), su valor, el precio tope
    /// y la prioridad; permite cambiar el tope y la prioridad o sacarlo. El buzón avisa cuando un objetivo queda libre, está por vencer o baja del tope.
    /// </summary>
    public sealed class CareerShortlistScreen : CareerPage
    {
        private const int Rows = 11;
        private static readonly float[] Centres = { 290f, 590f, 700f, 790f, 900f, 1050f, 1210f };
        private static readonly float[] Widths = { 400f, 190f, 80f, 80f, 150f, 160f, 190f };
        private static readonly Color Free = new Color(0.45f, 0.86f, 0.55f), Soon = new Color(0.97f, 0.8f, 0.3f);

        private readonly TextGrid _grid;
        private readonly UiButton _prev, _next, _back, _priority, _priceMinus, _pricePlus, _remove;
        private readonly Text _page, _detail, _slots;
        private List<ShortlistEntry> _entries = new List<ShortlistEntry>();
        private int _offset, _selected = -1;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerShortlistScreen(Transform root, ICareerHost host) : base(root, "ListaDeOjeo", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            UiKit.Label(p, "Titulo", new Vector2(480f, 932f), new Vector2(700f, 50f), Locale.Get("shortlist.title"), 34, UiTheme.Accent, TextAnchor.MiddleLeft);
            _grid = new TextGrid(p, "Objetivos", new Vector2(80f, 868f), 58f, Centres, Widths, Rows + 1, 21);
            _prev = UiKit.Button(p, "Anterior", new Vector2(700f, 120f), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _next = UiKit.Button(p, "Siguiente", new Vector2(1080f, 120f), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(890f, 120f), new Vector2(240f, 56f), string.Empty, 22, UiTheme.TextDim);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
            _slots = UiKit.Label(p, "Cupos", new Vector2(1640f, 850f), new Vector2(380f, 44f), string.Empty, 22, UiTheme.Gold);
            _detail = UiKit.Label(p, "Detalle", new Vector2(1640f, 690f), new Vector2(380f, 300f), Locale.Get("shortlist.pick"), 21, UiTheme.Text, TextAnchor.UpperLeft);
            _priority = UiKit.Button(p, "Prioridad", new Vector2(1640f, 500f), new Vector2(380f, 64f), string.Empty, 22, UiTheme.Button);
            _priceMinus = UiKit.Button(p, "TopeMenos", new Vector2(1520f, 420f), new Vector2(120f, 64f), "-10%", 22, UiTheme.Button);
            _pricePlus = UiKit.Button(p, "TopeMas", new Vector2(1760f, 420f), new Vector2(120f, 64f), "+10%", 22, UiTheme.Button);
            _remove = UiKit.Button(p, "Quitar", new Vector2(1640f, 330f), new Vector2(380f, 64f), Locale.Get("shortlist.remove"), 24, UiTheme.AccentDark);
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

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            int keepId = _selected >= 0 && _selected < _entries.Count ? _entries[_selected].PlayerId : -1; // la lista se reordena (prioridad): la selección sigue al jugador
            _entries = Session.Shortlist;
            _selected = keepId < 0 ? -1 : _entries.FindIndex(x => x.PlayerId == keepId);
            _slots.text = CareerText.Format("shortlist.slots", _entries.Count, Session.MaxShortlist);
            _grid.Clear();
            _grid.SetRow(0, Locale.Get("agents.col.player"), Locale.Get("agents.col.club"), Locale.Get("medical.col.pos"), Locale.Get("agents.col.rating"), Locale.Get("shortlist.col.state"),
                Locale.Get("career.col.value"), Locale.Get("shortlist.col.limit"));
            for (int k = 0; k < Rows && _offset + k < _entries.Count; k++)
            {
                ShortlistEntry e = _entries[_offset + k];
                Player p = Data.Players[e.PlayerId];
                int row = k + 1;
                TargetState st = Session.StateOf(p);
                _grid.SetRow(row, CareerText.Fit((p.FirstName.Length > 0 ? p.FirstName.Substring(0, 1) + ". " : string.Empty) + p.LastName, 20),
                    p.ClubId.HasValue ? CareerText.Fit(Data.Club(p.ClubId.Value).Name, 14) : Locale.Get("career.free_agent"), Locale.Get("pos." + p.Position),
                    Mathf.RoundToInt(Session.VisibleRating(p)).ToString(), Locale.Get("shortlist.state." + st), CareerText.Money(Session.MarketValueOf(p)),
                    e.TargetPrice > 0 ? CareerText.Money(e.TargetPrice) : "—");
                _grid.SetColor(row, 4, st == TargetState.FreeAgent ? Free : st == TargetState.Expiring ? Soon : UiTheme.Text);
                _grid.Highlight(row, _offset + k == _selected);
            }

            int pages = Mathf.Max(1, (_entries.Count + Rows - 1) / Rows);
            _page.text = CareerText.Format("career.page", _offset / Rows + 1, pages);
            _prev.SetVisible(pages > 1);
            _next.SetVisible(pages > 1);
            bool has = _selected >= 0 && _selected < _entries.Count;
            _priority.SetVisible(has);
            _priceMinus.SetVisible(has);
            _pricePlus.SetVisible(has);
            _remove.SetVisible(has);
            if (!has)
            {
                _detail.text = Locale.Get(_entries.Count == 0 ? "shortlist.empty" : "shortlist.pick");
                return;
            }

            ShortlistEntry sel = _entries[_selected];
            Player pl = Data.Players[sel.PlayerId];
            _detail.text = CareerText.Format("shortlist.detail", pl.FirstName + " " + pl.LastName, pl.AgeOn(Data.Today), Locale.Get("shortlist.state." + Session.StateOf(pl)),
                CareerText.Money(Session.MarketValueOf(pl)), sel.TargetPrice > 0 ? CareerText.Money(sel.TargetPrice) : "—");
            _priority.Label.text = CareerText.Format("shortlist.priority", Locale.Get("shortlist.prio." + sel.Priority));
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(CareerSection.Menu);
                return;
            }

            bool has = _selected >= 0 && _selected < _entries.Count;
            if (_prev.Root.activeSelf && _prev.Contains(p))
            {
                _offset = Mathf.Max(0, _offset - Rows);
            }
            else if (_next.Root.activeSelf && _next.Contains(p) && _offset + Rows < _entries.Count)
            {
                _offset += Rows;
            }
            else if (has && _priority.Contains(p))
            {
                ShortlistEntry e = _entries[_selected];
                Session.SetTarget(e.PlayerId, e.Priority % 3 + 1, e.TargetPrice);
            }
            else if (has && (_priceMinus.Contains(p) || _pricePlus.Contains(p)))
            {
                ShortlistEntry e = _entries[_selected];
                long basis = e.TargetPrice > 0 ? e.TargetPrice : Session.MarketValueOf(Data.Players[e.PlayerId]);
                long next = _pricePlus.Contains(p) ? (long)(basis * 1.1) + 1L : (long)(basis * 0.9);
                Session.SetTarget(e.PlayerId, e.Priority, next);
            }
            else if (has && _remove.Contains(p))
            {
                Session.RemoveFromShortlist(_entries[_selected].PlayerId);
                _selected = -1;
            }
            else
            {
                int row = _grid.RowAt(p);
                if (row >= 1 && _offset + row - 1 < _entries.Count)
                {
                    _selected = _offset + row - 1;
                }
            }

            Refresh();
        }
    }
}
