using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Buzón completo. A la izquierda, lo que espera una respuesta: sigue ahí hasta que se resuelve. A la derecha, todas las noticias por tema y por página,
    /// con las nuevas marcadas; tocar una abre la pantalla donde se amplía. Lo que se vio queda leído al cambiar de página o al salir.
    /// </summary>
    public sealed class CareerInboxScreen : CareerPage
    {
        private const int MatterRows = 7, NewsRows = 7, Filters = 7;
        private const float MatterStep = 104f, NewsStep = 98f, FilterStep = 172f;
        private readonly Text _mattersTitle, _mattersNone, _newsNone, _page;
        private readonly MatterRow[] _matterRow = new MatterRow[MatterRows];
        private readonly NewsRow[] _newsRow = new NewsRow[NewsRows];
        private readonly UiButton[] _filter = new UiButton[Filters];
        private readonly UiButton _back, _prev, _next, _readAll, _settings;
        private List<Matter> _matters = new List<Matter>();
        private int _category = -1; // −1: todas
        private int _offset;

        /// <summary>Crea la pantalla (oculta).</summary>
        public CareerInboxScreen(Transform root, ICareerHost host) : base(root, "BuzonCompleto", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "FondoAsuntos", new Vector2(330f, 550f), new Vector2(600f, 860f));
            _mattersTitle = UiTheme.Heading(p, "TituloAsuntos", new Vector2(320f, 940f), new Vector2(540f, 50f), Locale.Get("matter.title"), 34, UiTheme.Amber);
            _mattersNone = UiKit.Label(p, "SinAsuntos", new Vector2(330f, 780f), new Vector2(520f, 160f), Locale.Get("matter.none"), 26, UiTheme.TextDim);
            _mattersNone.horizontalOverflow = HorizontalWrapMode.Wrap;
            for (int i = 0; i < _matterRow.Length; i++)
            {
                _matterRow[i] = new MatterRow(p, "Asunto" + i, new Vector2(330f, 852f - i * MatterStep), new Vector2(560f, 96f), 26);
            }

            UiTheme.Frame(p, "FondoNoticias", new Vector2(1270f, 550f), new Vector2(1240f, 860f));
            for (int i = 0; i < Filters; i++)
            {
                _filter[i] = UiKit.Button(p, "Tema" + i, new Vector2(754f + i * FilterStep, 935f), new Vector2(FilterStep - 8f, 60f), Locale.Get(i == 0 ? "news.cat.all" : "news.cat." + (i - 1)), 20, UiTheme.Button);
            }

            _newsNone = UiKit.Label(p, "SinNoticias", new Vector2(1270f, 700f), new Vector2(900f, 60f), Locale.Get("inbox.empty"), 28, UiTheme.TextDim);
            for (int i = 0; i < NewsRows; i++)
            {
                _newsRow[i] = new NewsRow(p, "Noticia" + i, new Vector2(1270f, 850f - i * NewsStep), new Vector2(1190f, 92f), 28);
            }

            _prev = UiKit.Button(p, "Anteriores", new Vector2(760f, 160f), new Vector2(160f, 60f), "<", 30, UiTheme.Button);
            _next = UiKit.Button(p, "Siguientes", new Vector2(1160f, 160f), new Vector2(160f, 60f), ">", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(960f, 160f), new Vector2(220f, 50f), string.Empty, 26, UiTheme.TextDim);
            _settings = UiKit.Button(p, "ElegirAvisos", new Vector2(1420f, 160f), new Vector2(300f, 60f), Locale.Get("inbox.settings"), 24, UiTheme.Button);
            _readAll = UiKit.Button(p, "MarcarLeidas", new Vector2(1735f, 160f), new Vector2(300f, 60f), Locale.Get("inbox.read_all"), 24, UiTheme.Button);
            _back = UiKit.Button(p, "Volver", new Vector2(170f, 160f), new Vector2(240f, 60f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (!visible && Visible)
            {
                MarkShown();
            }
            else if (visible)
            {
                _offset = 0;
                _category = -1;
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

            _matters = Session.Matters();
            _mattersTitle.text = _matters.Count > 0 ? CareerText.Format("matter.title_count", _matters.Count) : Locale.Get("matter.title");
            _mattersNone.gameObject.SetActive(_matters.Count == 0);
            for (int i = 0; i < _matterRow.Length; i++)
            {
                _matterRow[i].Set(Session, i < _matters.Count ? _matters[i] : null);
            }

            int count = Count();
            _offset = Mathf.Clamp(_offset, 0, Mathf.Max(0, (count - 1) / NewsRows * NewsRows));
            IReadOnlyList<NewsItem> all = Session.Inbox.Items;
            int row = 0, seen = 0;
            for (int k = 0; k < all.Count && row < NewsRows; k++)
            {
                if (!Matches(all[k]) || seen++ < _offset)
                {
                    continue;
                }

                _newsRow[row++].Set(all[k], Host.NewsText(all[k]), Data.Today);
            }

            for (; row < NewsRows; row++)
            {
                _newsRow[row].Set(null, string.Empty, Data.Today);
            }

            _newsNone.gameObject.SetActive(count == 0);
            _prev.SetVisible(_offset > 0);
            _next.SetVisible(_offset + NewsRows < count);
            _page.text = count == 0 ? string.Empty : (_offset / NewsRows + 1) + " / " + ((count + NewsRows - 1) / NewsRows);
            _readAll.SetVisible(Session.Inbox.Unread > 0);
            for (int i = 0; i < Filters; i++)
            {
                _filter[i].Background.color = i - 1 == _category ? UiTheme.Selected : UiTheme.Button;
            }
        }

        private bool Matches(NewsItem item) => _category < 0 || (int)NewsCategories.Of(item.Key) == _category;

        private int Count()
        {
            int count = 0;
            foreach (NewsItem item in Session.Inbox.Chronological)
            {
                count += Matches(item) ? 1 : 0;
            }

            return count;
        }

        private void MarkShown()
        {
            foreach (NewsRow row in _newsRow)
            {
                if (row.Item != null)
                {
                    row.Item.Read = true;
                }
            }
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(CareerSection.Hub);
                Host.Request(CareerAction.AutoSave); // lo leído queda guardado
                return;
            }

            if (_settings.Contains(p))
            {
                Host.OpenFrom(CareerSection.Notifications, CareerSection.Inbox);
                return;
            }

            for (int i = 0; i < _matterRow.Length; i++)
            {
                if (_matterRow[i].Contains(p))
                {
                    Host.OpenMatter(_matters[i], CareerSection.Inbox);
                    return;
                }
            }

            foreach (NewsRow row in _newsRow)
            {
                if (row.Contains(p))
                {
                    Host.OpenNews(row.Item, CareerSection.Inbox);
                    return;
                }
            }

            bool prev = _prev.Root.activeSelf && _prev.Contains(p), next = _next.Root.activeSelf && _next.Contains(p);
            if (prev || next)
            {
                MarkShown();
                _offset += next ? NewsRows : -NewsRows;
                Refresh();
                return;
            }

            if (_readAll.Root.activeSelf && _readAll.Contains(p))
            {
                Session.Inbox.MarkAllRead();
                Refresh();
                return;
            }

            for (int i = 0; i < Filters; i++)
            {
                if (_filter[i].Contains(p))
                {
                    MarkShown();
                    _category = i - 1;
                    _offset = 0;
                    Refresh();
                    return;
                }
            }
        }
    }
}
