using System.Collections.Generic;
using Football.Core.Career;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Historial de los mercados de fichajes: se elige el mercado (verano o invierno de cada año) y se ven sus pases, los del club propio o los de todos,
    /// por fecha o por monto. Arriba, cuánto se gastó, cuánto entró y el pase más caro (D-292).
    /// </summary>
    public sealed class CareerTransferLogScreen : CareerPage
    {
        private const int Rows = 10, NameLength = 20;
        private const float Left = 85f, RowHeight = 54f, FirstRowY = 752f;
        private static readonly float[] Widths = { 110f, 400f, 90f, 80f, 90f, 310f, 310f, 180f, 180f };

        private readonly TextGrid _grid;
        private readonly UiButton _older, _newer, _mine, _all, _order, _pagePrev, _pageNext, _back;
        private readonly Text _market, _summary, _record, _page, _empty;
        private List<TransferPeriod> _periods = new List<TransferPeriod>();
        private List<TransferLogEntry> _entries = new List<TransferLogEntry>();
        private int _period, _offset;
        private bool _everyone, _byFee;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerTransferLogScreen(Transform root, ICareerHost host) : base(root, "HistorialDeMercados", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            UiTheme.Heading(p, "Titulo", new Vector2(410f, 926f), new Vector2(660f, 50f), Locale.Get("transferlog.title"), 34, UiTheme.Accent);
            _older = UiKit.Button(p, "MercadoAnterior", new Vector2(800f, 926f), new Vector2(90f, 64f), "<", 32, UiTheme.Button);
            _market = UiTheme.Heading(p, "Mercado", new Vector2(1010f, 926f), new Vector2(320f, 60f), string.Empty, 34, UiTheme.Gold);
            _newer = UiKit.Button(p, "MercadoSiguiente", new Vector2(1220f, 926f), new Vector2(90f, 64f), ">", 32, UiTheme.Button);
            _mine = UiKit.Button(p, "MiClub", new Vector2(1420f, 926f), new Vector2(220f, 64f), Locale.Get("transferlog.mine"), 26, UiTheme.Button);
            _all = UiKit.Button(p, "Todos", new Vector2(1660f, 926f), new Vector2(220f, 64f), Locale.Get("transferlog.all"), 26, UiTheme.Button);
            _summary = UiKit.Label(p, "Cuentas", new Vector2(960f, 862f), new Vector2(1750f, 40f), string.Empty, 28, UiTheme.Text, TextAnchor.MiddleLeft);
            _record = UiKit.Label(p, "MasCaro", new Vector2(960f, 816f), new Vector2(1750f, 40f), string.Empty, 26, UiTheme.Gold, TextAnchor.MiddleLeft);
            _grid = new TextGrid(p, "Pases", new Vector2(Left, FirstRowY), RowHeight, Centres(), Widths, Rows + 1, 26);
            _empty = UiKit.Label(p, "Vacio", new Vector2(960f, 520f), new Vector2(1400f, 120f), string.Empty, 32, UiTheme.TextDim);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
            _pagePrev = UiKit.Button(p, "PaginaAnterior", new Vector2(780f, 120f), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(960f, 120f), new Vector2(240f, 56f), string.Empty, 25, UiTheme.TextDim);
            _pageNext = UiKit.Button(p, "PaginaSiguiente", new Vector2(1140f, 120f), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _order = UiKit.Button(p, "Orden", new Vector2(1610f, 120f), new Vector2(380f, 64f), string.Empty, 26, UiTheme.Button);
        }

        private static float[] Centres()
        {
            var centres = new float[Widths.Length];
            float x = Left;
            for (int i = 0; i < Widths.Length; i++)
            {
                centres[i] = x + Widths[i] * 0.5f;
                x += Widths[i];
            }

            return centres;
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible)
            {
                _period = _offset = 0; // siempre arranca por el último mercado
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

            _periods = Session.TransferPeriods();
            _period = Mathf.Clamp(_period, 0, _periods.Count - 1);
            TransferPeriod period = _periods[_period];
            _entries = Session.TransfersOf(period, !_everyone, _byFee);
            _market.text = CareerText.Format(period.IsWinter ? "transferlog.winter" : "transferlog.summer", period.Year);
            _older.SetUsable(_period < _periods.Count - 1);
            _newer.SetUsable(_period > 0);
            _mine.Background.color = _everyone ? UiTheme.Button : UiTheme.AccentDark;
            _all.Background.color = _everyone ? UiTheme.AccentDark : UiTheme.Button;
            _order.Label.text = Locale.Get(_byFee ? "transferlog.by_fee" : "transferlog.by_date");
            RefreshSummary(period);
            _empty.text = _entries.Count == 0 ? Locale.Get(_everyone ? "transferlog.empty_all" : "transferlog.empty_mine") : string.Empty;
            _grid.Clear();
            if (_entries.Count > 0)
            {
                _grid.SetRow(0, Locale.Get("transferlog.col.date"), Locale.Get("agents.col.player"), Locale.Get("medical.col.pos"), Locale.Get("transferlog.col.age"), Locale.Get("agents.col.rating"),
                    Locale.Get("transferlog.col.from"), Locale.Get("transferlog.col.to"), Locale.Get("transferlog.col.kind"), Locale.Get("transferlog.col.fee"));
            }

            for (int k = 0; k < Rows && _offset + k < _entries.Count; k++)
            {
                WriteRow(k + 1, _entries[_offset + k]);
            }

            int pages = Mathf.Max(1, (_entries.Count + Rows - 1) / Rows);
            _page.text = pages > 1 ? CareerText.Format("career.page", _offset / Rows + 1, pages) : string.Empty;
            _pagePrev.SetVisible(pages > 1);
            _pageNext.SetVisible(pages > 1);
            _pagePrev.SetUsable(_offset > 0);
            _pageNext.SetUsable(_offset + Rows < _entries.Count);
        }

        private void RefreshSummary(TransferPeriod period)
        {
            if (_everyone)
            {
                _summary.text = CareerText.Format("transferlog.count", _entries.Count);
            }
            else
            {
                TransferBalance b = Session.BalanceOf(period);
                _summary.text = CareerText.Format("transferlog.balance", b.Arrivals, b.Departures, CareerText.Money(b.Spent), CareerText.Money(b.Income), CareerText.SignedMoney(b.Net));
            }

            TransferLogEntry top = Session.RecordDealOf(period, !_everyone);
            _record.text = top == null ? string.Empty
                : CareerText.Format("transferlog.record", top.Player, Club(top.Seller, false), Club(top.Buyer, false), CareerText.Money(top.Fee));
        }

        private void WriteRow(int row, TransferLogEntry e)
        {
            _grid.SetRow(row, CareerText.ShortDate(e.Date), CareerText.Fit(e.Player, 26), e.Position.HasValue ? Locale.Get("pos." + e.Position.Value) : "—", Known(e.Age), Known(e.Rating),
                Club(e.Seller, e.Kind == TransferLogKind.FreeAgent), Club(e.Buyer, e.Kind == TransferLogKind.Released), Locale.Get("transferlog.kind." + e.Kind), Fee(e));
            if (e.Mine != 0)
            {
                _grid.SetColor(row, e.Mine > 0 ? 6 : 5, UiTheme.AccentText); // el club propio, a la vista en la lista de todos
                _grid.SetColor(row, 8, e.Fee <= 0 ? UiTheme.TextDim : e.Mine > 0 ? UiTheme.Danger : UiTheme.PriorityLow);
                _grid.Highlight(row, _everyone);
            }
        }

        private static string Known(int value) => value > 0 ? CareerText.Num(value) : "—";

        // Un nombre largo va con su forma corta («Godoy Cruz»), no cortado con puntos.
        private string Club(string name, bool free)
        {
            if (free || name.Length == 0)
            {
                return free ? Locale.Get("transferlog.free") : "—";
            }

            var club = name.Length > NameLength ? Session.Data.Clubs.Find(c => c.Name == name) : null;
            return CareerText.Fit(club != null ? ClubLabel(club, NameLength) : name, NameLength);
        }


        // Lo que pagó el club propio lleva signo menos y lo que cobró, más.
        private static string Fee(TransferLogEntry e) =>
            e.Fee < 0 ? "—" : e.Fee == 0 ? Locale.Get("transferlog.no_cost") : e.Mine == 0 ? CareerText.Money(e.Fee) : CareerText.SignedMoney(-e.Mine * e.Fee);

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Menu));
                return;
            }

            if (Pressed(_older, p))
            {
                _period++;
                _offset = 0;
            }
            else if (Pressed(_newer, p))
            {
                _period--;
                _offset = 0;
            }
            else if (_mine.Contains(p) || _all.Contains(p))
            {
                _everyone = _all.Contains(p);
                _offset = 0;
            }
            else if (_order.Contains(p))
            {
                _byFee = !_byFee;
                _offset = 0;
            }
            else if (Pressed(_pagePrev, p))
            {
                _offset = Mathf.Max(0, _offset - Rows);
            }
            else if (Pressed(_pageNext, p))
            {
                _offset += Rows;
            }

            Refresh();
        }

        private static bool Pressed(UiButton button, Vector2 p) => button.Root.activeSelf && button.Contains(p);
    }
}
