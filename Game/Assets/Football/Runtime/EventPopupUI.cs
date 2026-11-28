using System;
using System.Text;
using Football.Core.Career;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Popup modal bloqueante de la carrera: un evento inesperado con tres decisiones (cada una con su pista de impacto) y el botón RESOLVER que aplica los efectos, o el popup crítico de
    /// CONTRATO RESCINDIDO con borde rojo y la camiseta con el pecho vacío. Velo oscuro al 88 %, caja de esquinas rectas con borde de 2 px y marcas «+» en las cuatro esquinas.
    /// Sin lógica de juego: la resuelve <see cref="CareerSession"/>.
    /// </summary>
    public sealed class EventPopupUI : CareerPage
    {
        private const float BackdropAlpha = 0.88f;
        private static readonly Vector2 Centre = new Vector2(960f, 540f), BoxSize = new Vector2(1240f, 680f);
        private const float RowHeight = 100f, RowSpacing = 108f, RowWidth = 1160f, FirstRowY = 575f;
        private const int Rows = 3;

        private readonly Image _edge;
        private readonly Text _tag, _title, _body;
        private readonly Image[] _rowEdge = new Image[Rows];
        private readonly UiButton[] _row = new UiButton[Rows];
        private readonly Text[] _rowTitle = new Text[Rows], _rowHint = new Text[Rows];
        private readonly UiButton _resolve;
        private readonly SponsorShirt _shirt;
        private PendingEvent _event;
        private RescissionNotice _notice;
        private int _selected = -1;

        /// <summary>Se llama al cerrarse el popup (para mostrar el siguiente, si hay otro pendiente).</summary>
        public Action Closed;

        /// <summary>Crea el popup (oculto).</summary>
        public EventPopupUI(Transform root, ICareerHost host) : base(root, "PopupEvento", host)
        {
            Transform p = Panel;
            UiKit.Panel(p, "Velo", UiKit.Reference * 0.5f, UiKit.FullScreenSize, new Color(0f, 0f, 0f, BackdropAlpha));
            Image fill = UiTheme.Frame(p, "Caja", Centre, BoxSize);
            fill.color = new Color(0.059f, 0.102f, 0.09f, 1f); // #0f1a17
            _edge = UiTheme.FrameEdge(fill);
            float left = Centre.x - BoxSize.x * 0.5f, top = Centre.y + BoxSize.y * 0.5f;
            _tag = UiKit.Label(p, "Prioridad", new Vector2(left + 60f + 150f, top - 50f), new Vector2(300f, 40f), string.Empty, 26, UiTheme.Amber, TextAnchor.MiddleLeft);
            _title = UiKit.Label(p, "Titulo", new Vector2(Centre.x, top - 115f), new Vector2(1120f, 70f), string.Empty, 46, UiTheme.Text, TextAnchor.MiddleLeft);
            _body = UiKit.Label(p, "Descripcion", new Vector2(Centre.x, top - 225f), new Vector2(1120f, 130f), string.Empty, 26, UiTheme.Body, TextAnchor.UpperLeft, false);
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            _body.verticalOverflow = VerticalWrapMode.Truncate;
            _shirt = new SponsorShirt(p, new Vector2(Centre.x + 350f, Centre.y - 40f), 2.4f);
            for (int i = 0; i < Rows; i++)
            {
                float y = FirstRowY - i * RowSpacing;
                _rowEdge[i] = UiKit.Panel(p, "BordeFila" + i, new Vector2(Centre.x, y), new Vector2(RowWidth + 4f, RowHeight + 4f), UiTheme.Line);
                _row[i] = UiKit.Button(p, "Fila" + i, new Vector2(Centre.x, y), new Vector2(RowWidth, RowHeight), string.Empty, 20, UiTheme.Panel);
                _rowTitle[i] = UiKit.Label(p, "TituloFila" + i, new Vector2(Centre.x - 160f, y), new Vector2(720f, RowHeight - 10f), string.Empty, 28, UiTheme.Text, TextAnchor.MiddleLeft);
                _rowHint[i] = UiKit.Label(p, "PistaFila" + i, new Vector2(Centre.x + 400f, y), new Vector2(360f, RowHeight - 10f), string.Empty, 22, UiTheme.TextDim, TextAnchor.MiddleRight);
            }

            _resolve = UiKit.Button(p, "Resolver", new Vector2(Centre.x + BoxSize.x * 0.5f - 60f - 190f, Centre.y - BoxSize.y * 0.5f + 70f), new Vector2(380f, 88f), Locale.Get("event.resolve"), 36, UiTheme.Accent);
            _resolve.Label.color = UiTheme.OnAccent;
        }

        private static string NameOf(Player pl) => pl == null ? string.Empty : (pl.FirstName + " " + pl.LastName).Trim();

        private static Color PriorityColor(OpsPriority p) => p == OpsPriority.Critical ? UiTheme.Danger : p == OpsPriority.High ? UiTheme.Amber : UiTheme.PriorityLow;

        private static string PriorityText(OpsPriority p) => Locale.Get(p == OpsPriority.Critical ? "ops.priority.critical" : p == OpsPriority.High ? "ops.priority.high" : "ops.priority.low");

        /// <summary>Muestra un evento inesperado y bloquea la pantalla hasta resolverlo.</summary>
        /// <param name="pending">Evento pendiente con sus jugadores.</param>
        public void ShowEvent(PendingEvent pending)
        {
            _event = pending;
            _notice = null;
            _selected = -1;
            OpsPriority priority = pending.Definition.PriorityEnum;
            _edge.color = UiTheme.Accent;
            _tag.text = PriorityText(priority);
            _tag.color = PriorityColor(priority);
            string id = pending.Definition.id;
            _title.text = Locale.Get("event." + id + ".title");
            _body.text = Locale.Get("event." + id + ".desc").Replace("{PLAYER_NAME}", NameOf(pending.Player1)).Replace("{PLAYER_2_NAME}", NameOf(pending.Player2));
            for (int i = 0; i < Rows; i++)
            {
                bool has = i < pending.Definition.options.Count;
                _row[i].SetVisible(has);
                _rowEdge[i].gameObject.SetActive(has);
                _rowTitle[i].gameObject.SetActive(has);
                _rowHint[i].gameObject.SetActive(has);
                if (has)
                {
                    EventOption option = pending.Definition.options[i];
                    _rowTitle[i].text = Locale.Get("event." + id + ".opt." + option.id);
                    _rowHint[i].text = HintText(option);
                }
            }

            _shirt.Set(KitColors.From(TeamOf(Data.Club(Data.UserClubId)).Home), new KitData());
            _shirt.Root.SetActive(false);
            SetVisible(true);
        }

        /// <summary>Muestra el popup crítico de contrato rescindido: el detalle de las penalidades y la camiseta con el pecho vacío.</summary>
        /// <param name="notice">Aviso de la rescisión.</param>
        public void ShowRescission(RescissionNotice notice)
        {
            _notice = notice;
            _event = null;
            _selected = -1;
            _edge.color = UiTheme.Danger;
            _tag.text = PriorityText(OpsPriority.Critical);
            _tag.color = UiTheme.Danger;
            _title.text = Locale.Get("sponsor.rescinded.title");
            _body.text = string.Format(System.Globalization.CultureInfo.InvariantCulture, Locale.Get("sponsor.rescinded.body"), notice.SponsorName,
                Locale.Get("sponsor.challenge." + notice.ChallengeId), CareerText.Money(notice.LostBonus), notice.Penalty);
            _body.rectTransform.sizeDelta = new Vector2(700f, 330f);
            _body.rectTransform.anchoredPosition = new Vector2(Centre.x - 250f, Centre.y + 20f);
            for (int i = 0; i < Rows; i++)
            {
                _row[i].SetVisible(false);
                _rowEdge[i].gameObject.SetActive(false);
                _rowTitle[i].gameObject.SetActive(false);
                _rowHint[i].gameObject.SetActive(false);
            }

            KitData kit = KitData.FromDefinition(TeamOf(Data.Club(Data.UserClubId)).Home); // sin texto: el pecho queda vacío
            _shirt.Set(KitColors.From(TeamOf(Data.Club(Data.UserClubId)).Home), kit);
            _shirt.Root.SetActive(true);
            _resolve.Label.text = Locale.Get("sponsor.rescinded.ok");
            SetVisible(true);
        }

        private static string HintText(EventOption option)
        {
            var sb = new StringBuilder();
            foreach (System.Collections.Generic.KeyValuePair<string, int> hint in CareerEventManager.Hints(option))
            {
                if (sb.Length > 0)
                {
                    sb.Append("  ·  ");
                }

                sb.Append(Locale.Get("event.hint." + hint.Key)).Append(hint.Value > 0 ? " +" : " -");
            }

            return sb.ToString();
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            bool isEvent = _event != null;
            for (int i = 0; i < Rows && isEvent; i++)
            {
                bool on = i == _selected;
                _row[i].Background.color = on ? UiTheme.Selected : UiTheme.Panel;
                _rowEdge[i].color = on ? UiTheme.Accent : UiTheme.Line;
                _rowTitle[i].color = on ? UiTheme.AccentText : UiTheme.Text;
            }

            if (isEvent)
            {
                _resolve.Label.text = Locale.Get("event.resolve");
            }

            _resolve.Background.color = isEvent && _selected < 0 ? UiTheme.Button : UiTheme.Accent;
            _resolve.Label.color = isEvent && _selected < 0 ? UiTheme.TextMuted : UiTheme.OnAccent;
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_notice != null)
            {
                if (_resolve.Contains(p))
                {
                    Close();
                }

                return;
            }

            if (_event == null)
            {
                return;
            }

            for (int i = 0; i < Rows && i < _event.Definition.options.Count; i++)
            {
                if (_row[i].Contains(p))
                {
                    _selected = i;
                    Refresh();
                    return;
                }
            }

            if (_resolve.Contains(p) && _selected >= 0)
            {
                Session.ResolveEvent(_selected);
                Close();
            }
        }

        private void Close()
        {
            _event = null;
            _notice = null;
            _body.rectTransform.sizeDelta = new Vector2(1120f, 130f);
            _body.rectTransform.anchoredPosition = new Vector2(Centre.x, Centre.y + BoxSize.y * 0.5f - 225f);
            SetVisible(false);
            Closed?.Invoke();
        }
    }
}
