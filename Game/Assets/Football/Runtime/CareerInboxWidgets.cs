using System;
using System.Globalization;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Cómo se cuentan los asuntos por resolver y las noticias: icono, color, texto y la pantalla donde se atienden.</summary>
    public static class InboxText
    {
        /// <summary>Color de un tema del buzón.</summary>
        /// <param name="category">Tema.</param>
        public static Color ColorOf(NewsCategory category) => UiTheme.MosaicColor((int)category);

        /// <summary>Icono de un asunto.</summary>
        /// <param name="kind">Asunto.</param>
        public static TileIconKind IconOf(MatterKind kind)
        {
            switch (kind)
            {
                case MatterKind.Offer: return TileIconKind.Arrows;
                case MatterKind.Supporters: return TileIconKind.Stadium;
                case MatterKind.JobOffers: return TileIconKind.Briefcase;
                case MatterKind.Unavailable: return TileIconKind.Pitch;
                case MatterKind.Contract:
                case MatterKind.RenewalReply:
                case MatterKind.Expiring: return TileIconKind.Document;
                case MatterKind.PreSeasonOffers: return TileIconKind.Trophy;
                case MatterKind.PreSeasonPlan:
                case MatterKind.Debt: return TileIconKind.Gauge;
                default: return TileIconKind.Person;
            }
        }

        private const int MatterClubLength = 18; // con más, el aviso entero pide tres renglones y la letra se achica

        /// <summary>Frase del asunto, con nombres y montos.</summary>
        /// <param name="session">Partida.</param>
        /// <param name="m">Asunto.</param>
        public static string Describe(CareerSession session, Matter m)
        {
            CareerData d = session.Data;
            string player = d.Players.TryGetValue(m.PlayerId, out Player p) ? p.LastName : string.Empty;
            Club from = m.ClubId != 0 ? d.Club(m.ClubId) : null;
            string club = from == null ? string.Empty : CareerPage.ClubLabel(from, MatterClubLength);
            string key = "matter." + m.Kind.ToString().ToLowerInvariant();
            switch (m.Kind)
            {
                case MatterKind.Offer: return CareerText.Format(key, club, player, CareerText.Money(m.Amount));
                case MatterKind.Supporters: return CareerText.Format(key, CareerText.Price(m.Amount));
                case MatterKind.LeaveRequest: return CareerText.Format(key, player);
                case MatterKind.RenewalReply: return CareerText.Format(key, player, CareerText.Money(m.Amount));
                case MatterKind.JobOffers: return m.Count == 1 ? CareerText.Format(key + ".one", club) : CareerText.Format(key + ".many", m.Count);
                case MatterKind.Contract: return CareerText.Format(key, club, CareerText.Price(m.Amount));
                case MatterKind.PreSeasonPlan: return Locale.Get(key);
                case MatterKind.Debt: return CareerText.Format(key, CareerText.Money(m.Amount));
                default: return m.Count == 1 ? CareerText.Format(key + ".one", player) : CareerText.Format(key + ".many", m.Count);
            }
        }

        /// <summary>Plazo del asunto («quedan 3 días»), o vacío si no tiene.</summary>
        /// <param name="m">Asunto.</param>
        public static string Deadline(Matter m) => m.DaysLeft < 0 ? string.Empty : DaysLeft(m.DaysLeft);

        /// <summary>Días que quedan para algo: «vence hoy», «queda 1 día» o «quedan 3 días».</summary>
        /// <param name="days">Días.</param>
        public static string DaysLeft(int days) =>
            days <= 0 ? Locale.Get("matter.days.zero") : days == 1 ? Locale.Get("matter.days.one") : CareerText.Format("matter.days.many", days);

        /// <summary>Fecha de una noticia: «Hoy», «Ayer» o el día.</summary>
        /// <param name="date">Fecha de la noticia.</param>
        /// <param name="today">Hoy.</param>
        public static string Day(DateTime date, DateTime today)
        {
            int days = (int)(today.Date - date.Date).TotalDays;
            return days <= 0 ? Locale.Get("news.today") : days == 1 ? Locale.Get("news.yesterday") : date.ToString("dd/MM", CultureInfo.InvariantCulture);
        }

        /// <summary>Pantalla donde se atiende o se amplía una noticia.</summary>
        /// <param name="key">Clave de la noticia.</param>
        public static CareerSection SectionOf(string key)
        {
            string k = key ?? string.Empty;
            bool Has(string part) => k.IndexOf(part, StringComparison.Ordinal) >= 0;
            if (Has("injury") || Has("training_out") || Has("relapse")) { return CareerSection.Medical; }
            if (Has("recruit") || Has("leave_")) { return CareerSection.Recruiting; }
            if (Has("trip_")) { return CareerSection.Matchday; }
            if (Has("youth") || Has("reserve")) { return CareerSection.Reserve; }
            if (Has("feud") || Has("promise") || Has("upset") || Has("mentor")) { return CareerSection.Dressing; }
            if (Has("target_") || Has("scout")) { return CareerSection.Shortlist; }
            if (Has("staff_")) { return CareerSection.Staff; }
            if (Has("debt_points")) { return CareerSection.Standings; }
            if (Has("budget_") || Has("debt_") || Has("instalment_")) { return CareerSection.Finance; }
            if (Has("sponsor") || Has("board") || Has("manager")) { return CareerSection.Office; }
            if (Has("dt_rene") || Has("dt_demand") || Has("dt_spared")) { return CareerSection.CoachContract; }
            if (Has("job_") || Has("dt_")) { return CareerSection.JobOffers; }
            if (Has("facility_upgraded") || Has("stadium_work_done") || Has("stands_built") || Has("stadium_painted")) { return CareerSection.Works; }
            if (Has("project")) { return CareerSection.Projects; }
            if (Has("record")) { return CareerSection.History; }
            if (Has("world_")) { return CareerSection.WorldLeagues; }
            if (Has("news.pre_")) { return CareerSection.PreSeason; }
            if (Has("news.result")) { return CareerSection.Reports; }
            switch (NewsCategories.Of(k))
            {
                case NewsCategory.Squad: return CareerSection.Squad;
                case NewsCategory.Transfers: return CareerSection.Transfers;
                case NewsCategory.Contracts: return CareerSection.Contracts;
                case NewsCategory.Board: return CareerSection.Office;
                case NewsCategory.Club: return CareerSection.Stadium;
                default: return CareerSection.Standings;
            }
        }
    }

    /// <summary>Renglón de un asunto por resolver: icono sobre color de alerta, frase, plazo y flecha. Se toca para atenderlo.</summary>
    public sealed class MatterRow
    {
        private const float Pad = 14f, ArrowWidth = 36f;
        private readonly GameObject _root;
        private readonly Vector2 _center, _size;
        private readonly IconView _icon;
        private readonly Text _text;

        /// <summary>Crea el renglón (oculto).</summary>
        /// <param name="parent">Dónde se dibuja.</param>
        /// <param name="name">Nombre de los objetos.</param>
        /// <param name="center">Centro.</param>
        /// <param name="size">Tamaño.</param>
        /// <param name="fontSize">Tamaño de letra de la frase.</param>
        public MatterRow(Transform parent, string name, Vector2 center, Vector2 size, int fontSize)
        {
            _center = center;
            _size = size;
            Transform g = CareerPage.CreateGroup(parent, name);
            _root = g.gameObject;
            float left = center.x - size.x * 0.5f, icon = size.y - 2f * Pad;
            UiTheme.FrameEdge(UiTheme.Frame(g, "Fondo", center, size)).color = UiTheme.Amber;
            _icon = new IconView(g, "Icono", new Vector2(left + Pad + icon * 0.5f, center.y), icon);
            float textLeft = left + icon + 2f * Pad, textWidth = size.x - icon - 3f * Pad - ArrowWidth;
            _text = UiKit.Label(g, "Texto", new Vector2(textLeft + textWidth * 0.5f, center.y), new Vector2(textWidth, size.y - 8f), string.Empty, fontSize, UiTheme.Text, TextAnchor.MiddleLeft);
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiKit.Label(g, "Flecha", new Vector2(center.x + size.x * 0.5f - ArrowWidth * 0.6f, center.y), new Vector2(ArrowWidth, size.y), ">", 28, UiTheme.Amber);
            _root.SetActive(false);
        }

        /// <summary>Muestra un asunto, o esconde el renglón con null.</summary>
        /// <param name="session">Partida.</param>
        /// <param name="matter">Asunto.</param>
        public void Set(CareerSession session, Matter matter)
        {
            _root.SetActive(matter != null);
            if (matter == null)
            {
                return;
            }

            _icon.Set(InboxText.IconOf(matter.Kind), UiTheme.Amber, UiTheme.Panel);
            string deadline = InboxText.Deadline(matter); // sigue a la frase: en un renglón propio, los dos quedaban con letra ilegible
            _text.text = InboxText.Describe(session, matter)
                + (deadline.Length > 0 ? "  ·  <color=#" + ColorUtility.ToHtmlStringRGB(UiTheme.Amber) + ">" + deadline + "</color>" : string.Empty);
        }

        /// <summary>El toque cae en el renglón (y está a la vista).</summary>
        /// <param name="p">Punto.</param>
        public bool Contains(Vector2 p) => _root.activeSelf && Mathf.Abs(p.x - _center.x) <= _size.x * 0.5f && Mathf.Abs(p.y - _center.y) <= _size.y * 0.5f;
    }

    /// <summary>Renglón de una noticia: barra del color del tema, día y tema en una línea chica, y la noticia en letra grande. Las nuevas llevan un punto y van más claras.</summary>
    public sealed class NewsRow
    {
        private const float Bar = 8f, Pad = 14f, Dot = 14f, TagHeight = 28f;
        private readonly GameObject _root;
        private readonly Vector2 _center, _size;
        private readonly Image _bar, _dot;
        private readonly Text _tag, _text;

        /// <summary>Noticia que muestra (null si está vacío).</summary>
        public NewsItem Item { get; private set; }

        /// <summary>Crea el renglón (oculto).</summary>
        /// <param name="parent">Dónde se dibuja.</param>
        /// <param name="name">Nombre de los objetos.</param>
        /// <param name="center">Centro.</param>
        /// <param name="size">Tamaño.</param>
        /// <param name="fontSize">Tamaño de letra de la noticia.</param>
        public NewsRow(Transform parent, string name, Vector2 center, Vector2 size, int fontSize)
        {
            _center = center;
            _size = size;
            Transform g = CareerPage.CreateGroup(parent, name);
            _root = g.gameObject;
            float left = center.x - size.x * 0.5f, top = center.y + size.y * 0.5f, tag = TagHeight, width = size.x - Bar - 2f * Pad;
            _bar = UiKit.Panel(g, "Tema", new Vector2(left + Bar * 0.5f, center.y), new Vector2(Bar, size.y - 6f), UiTheme.Accent);
            _dot = UiKit.Panel(g, "Nueva", new Vector2(center.x + size.x * 0.5f - Pad, top - tag * 0.5f - 2f), new Vector2(Dot, Dot), UiTheme.Warning, true);
            float x = left + Bar + Pad + width * 0.5f;
            _tag = UiKit.Label(g, "Dia", new Vector2(x, top - tag * 0.5f - 2f), new Vector2(width, tag), string.Empty, Mathf.RoundToInt(fontSize * 0.82f), UiTheme.Accent, TextAnchor.MiddleLeft);
            _text = UiKit.Label(g, "Texto", new Vector2(x, center.y - tag * 0.5f), new Vector2(width, size.y - tag - 4f), string.Empty, fontSize, UiTheme.Text, TextAnchor.UpperLeft);
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _root.SetActive(false);
        }

        /// <summary>Muestra una noticia, o esconde el renglón con null.</summary>
        /// <param name="item">Noticia.</param>
        /// <param name="text">Texto ya armado.</param>
        /// <param name="today">Fecha de hoy.</param>
        public void Set(NewsItem item, string text, DateTime today)
        {
            Item = item;
            _root.SetActive(item != null);
            if (item == null)
            {
                return;
            }

            NewsCategory category = NewsCategories.Of(item.Key);
            Color color = InboxText.ColorOf(category);
            bool fresh = !item.Read && !NewsCategories.IsMinor(item.Key);
            _bar.color = color;
            _dot.gameObject.SetActive(fresh);
            _tag.text = InboxText.Day(item.Date, today) + "  ·  " + Locale.Get("news.cat." + (int)category);
            _tag.color = color;
            _text.text = text;
            _text.color = fresh ? UiTheme.Text : UiTheme.TextDim;
        }

        /// <summary>El toque cae en el renglón (y está a la vista).</summary>
        /// <param name="p">Punto.</param>
        public bool Contains(Vector2 p) => _root.activeSelf && Mathf.Abs(p.x - _center.x) <= _size.x * 0.5f && Mathf.Abs(p.y - _center.y) <= _size.y * 0.5f;
    }
}
