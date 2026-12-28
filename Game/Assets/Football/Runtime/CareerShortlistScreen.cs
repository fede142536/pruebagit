using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Lista de ojeo: los jugadores que el usuario sigue u ojea (se agregan desde el mercado). Muestra su situación (en su club, contrato por vencer, libre), cómo va el ojeo, su
    /// valor y el precio tope; desde acá se manda al ojeador, se va a negociar, se cambian el tope y la prioridad o se lo saca. El buzón avisa cuando un objetivo queda libre, está
    /// por vencer o baja del tope (D-257).
    /// </summary>
    public sealed class CareerShortlistScreen : CareerPage
    {
        private const int Rows = 11;
        private static readonly float[] Centres = { 220f, 477f, 627f, 700f, 805f, 960f, 1118f, 1280f };
        private static readonly float[] Widths = { 270f, 240f, 70f, 76f, 134f, 176f, 140f, 184f };
        private static readonly Color Free = new Color(0.45f, 0.86f, 0.55f), Soon = new Color(0.97f, 0.8f, 0.3f);

        private readonly TextGrid _grid;
        private readonly UiButton _prev, _next, _back, _market, _negotiate, _scout, _priority, _priceMinus, _pricePlus, _remove;
        private readonly Text _page, _detail, _slots, _price;
        private List<ShortlistEntry> _entries = new List<ShortlistEntry>();
        private int _offset, _selected = -1;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerShortlistScreen(Transform root, ICareerHost host) : base(root, "ListaDeOjeo", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            UiTheme.Heading(p, "Titulo", new Vector2(430f, 926f), new Vector2(700f, 50f), Locale.Get("shortlist.title"), 34, UiTheme.Accent);
            _grid = new TextGrid(p, "Objetivos", new Vector2(80f, 868f), 58f, Centres, Widths, Rows + 1, 21);
            _prev = UiKit.Button(p, "Anterior", new Vector2(700f, 120f), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _next = UiKit.Button(p, "Siguiente", new Vector2(1080f, 120f), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(890f, 120f), new Vector2(240f, 56f), string.Empty, 25, UiTheme.TextDim);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
            _slots = UiKit.Label(p, "Cupos", new Vector2(1640f, 880f), new Vector2(380f, 44f), string.Empty, 25, UiTheme.Gold);
            _detail = UiKit.Label(p, "Detalle", new Vector2(1640f, 745f), new Vector2(380f, 220f), Locale.Get("shortlist.pick"), 25, UiTheme.Text, TextAnchor.UpperLeft);
            _market = UiKit.Button(p, "IrAlMercado", new Vector2(1640f, 560f), new Vector2(380f, 84f), Locale.Get("shortlist.market"), 28, UiTheme.AccentDark);
            _negotiate = UiKit.Button(p, "Negociar", new Vector2(1640f, 585f), new Vector2(380f, 74f), Locale.Get("shortlist.negotiate"), 28, UiTheme.AccentDark);
            _scout = UiKit.Button(p, "Ojear", new Vector2(1640f, 501f), new Vector2(380f, 74f), string.Empty, 26, UiTheme.Button);
            _priority = UiKit.Button(p, "Prioridad", new Vector2(1640f, 417f), new Vector2(380f, 74f), string.Empty, 26, UiTheme.Button);
            _priceMinus = UiKit.Button(p, "TopeMenos", new Vector2(1500f, 333f), new Vector2(100f, 74f), "-10%", 25, UiTheme.Button);
            _price = UiKit.Label(p, "Tope", new Vector2(1640f, 333f), new Vector2(170f, 74f), string.Empty, 24, UiTheme.Text);
            _pricePlus = UiKit.Button(p, "TopeMas", new Vector2(1780f, 333f), new Vector2(100f, 74f), "+10%", 25, UiTheme.Button);
            _remove = UiKit.Button(p, "Quitar", new Vector2(1640f, 249f), new Vector2(380f, 74f), Locale.Get("shortlist.remove"), 25, UiTheme.Button);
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
            _grid.SetRow(0, Locale.Get("agents.col.player"), Locale.Get("agents.col.club"), Locale.Get("medical.col.pos"), Locale.Get("agents.col.rating"), Locale.Get("shortlist.col.state"), Locale.Get("shortlist.col.scouting"),
                Locale.Get("career.col.value"), Locale.Get("shortlist.col.limit"));
            for (int k = 0; k < Rows && _offset + k < _entries.Count; k++)
            {
                ShortlistEntry e = _entries[_offset + k];
                Player p = Data.Players[e.PlayerId];
                int row = k + 1;
                TargetState st = Session.StateOf(p);
                _grid.SetRow(row, CareerText.Fit((p.FirstName.Length > 0 ? p.FirstName.Substring(0, 1) + ". " : string.Empty) + p.LastName, 20),
                    p.ClubId.HasValue ? CareerText.Fit(Data.Club(p.ClubId.Value).Name, 18) : Locale.Get("career.free_agent"), Locale.Get("pos." + p.Position),
                    CareerText.Num(Session.VisibleRating(p)), Locale.Get("shortlist.state." + st), ScoutingShort(e.PlayerId), CareerText.Money(Session.MarketValueOf(p)),
                    e.TargetPrice > 0 ? CareerText.Money(e.TargetPrice) : "—");
                _grid.SetColor(row, 4, st == TargetState.FreeAgent ? Free : st == TargetState.Expiring ? Soon : UiTheme.Text);
                _grid.SetColor(row, 5, Session.ScoutingOf(e.PlayerId).DaysLeft >= 0 ? UiTheme.AccentText : UiTheme.Text);
                _grid.Highlight(row, _offset + k == _selected);
            }

            int pages = Mathf.Max(1, (_entries.Count + Rows - 1) / Rows);
            _page.text = pages > 1 ? CareerText.Format("career.page", _offset / Rows + 1, pages) : string.Empty;
            _prev.SetVisible(pages > 1);
            _next.SetVisible(pages > 1);
            bool has = _selected >= 0 && _selected < _entries.Count;
            _market.SetVisible(!has);
            _negotiate.SetVisible(has);
            _scout.SetVisible(has);
            _priority.SetVisible(has);
            _priceMinus.SetVisible(has);
            _pricePlus.SetVisible(has);
            _remove.SetVisible(has);
            _price.text = string.Empty;
            if (!has)
            {
                _detail.text = Locale.Get(_entries.Count == 0 ? "shortlist.empty" : "shortlist.pick");
                return;
            }

            ShortlistEntry sel = _entries[_selected];
            Player pl = Data.Players[sel.PlayerId];
            TargetState state = Session.StateOf(pl);
            bool available = state != TargetState.Mine && state != TargetState.Gone;
            _detail.text = CareerText.Format("shortlist.detail", pl.FirstName + " " + pl.LastName, pl.AgeOn(Data.Today), Locale.Get("shortlist.state." + state),
                CareerText.Money(Session.MarketValueOf(pl)), CareerText.Scouting(Session, sel.PlayerId));
            _negotiate.SetVisible(available);
            _scout.SetVisible(available);
            _scout.Label.text = Locale.Get(Session.ScoutingOf(sel.PlayerId).DaysLeft >= 0 ? "shortlist.scouting" : "career.scout");
            _scout.Label.color = Session.ScoutingOf(sel.PlayerId).DaysLeft >= 0 ? UiTheme.TextDim : UiTheme.Text;
            _price.text = CareerText.Format("shortlist.limit", sel.TargetPrice > 0 ? CareerText.Money(sel.TargetPrice) : "—");
            _priority.Label.text = CareerText.Format("shortlist.priority", Locale.Get("shortlist.prio." + sel.Priority));
        }

        // Cómo va el ojeo, para la columna: días que faltan, cuánto se lo conoce o que nadie lo miró.
        private string ScoutingShort(int playerId)
        {
            (int days, float knowledge) = Session.ScoutingOf(playerId);
            return days >= 0 ? CareerText.Format("scouting.short_days", days) : knowledge > 0f ? CareerText.Percent(knowledge) : "—";
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Menu));
                return;
            }

            if (_market.Contains(p))
            {
                Host.OpenFrom(CareerSection.Market, CareerSection.Shortlist);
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
            else if (has && _negotiate.Contains(p))
            {
                Host.OpenMarketPlayer(_entries[_selected].PlayerId, CareerSection.Shortlist);
                return;
            }
            else if (has && _scout.Contains(p))
            {
                int id = _entries[_selected].PlayerId;
                bool sent = Session.SendScout(id);
                Host.SetStatus(sent ? CareerText.Format("career.scout_sent", Session.ScoutingOf(id).DaysLeft) : Locale.Get("career.scout_busy"));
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
