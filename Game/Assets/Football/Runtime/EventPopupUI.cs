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
        private static readonly Vector2 Centre = new Vector2(960f, 540f), CardSize = new Vector2(1500f, 820f);
        private static readonly Color CardColor = UiTheme.Card;   // el fondo de la ilustración se funde con este color
        private const float HeroHeight = 470f, TextWidth = 700f, TextBottom = 340f, EventBodyHeight = 130f, NoticeBodyHeight = 330f;
        private const float OptionWidth = 470f, OptionHeight = 170f, OptionStep = 480f, OptionY = 375f;
        private const int Rows = 3;

        private readonly Image _edge;
        private readonly RawImage _hero;
        private readonly Image _tagBar;
        private readonly Text _tag, _who, _title, _body, _pick;
        private readonly Image[] _rowEdge = new Image[Rows], _badge = new Image[Rows];
        private readonly UiButton[] _row = new UiButton[Rows];
        private readonly Text[] _rowTitle = new Text[Rows], _rowHint = new Text[Rows], _rowNumber = new Text[Rows];
        private readonly UiButton _resolve;
        private readonly SponsorShirt _shirt;
        private Texture2D _heroTexture;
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
            Image fill = UiTheme.Frame(p, "Caja", Centre, CardSize);
            fill.color = CardColor;
            _edge = UiTheme.FrameEdge(fill);
            float left = Centre.x - CardSize.x * 0.5f, top = Centre.y + CardSize.y * 0.5f;

            // Ilustración del evento (se arma al mostrarlo) pegada al borde de arriba de la tarjeta.
            var heroObject = new GameObject("Ilustracion", typeof(RectTransform));
            heroObject.transform.SetParent(p, false);
            var heroRect = (RectTransform)heroObject.transform;
            heroRect.anchorMin = heroRect.anchorMax = Vector2.zero;
            heroRect.pivot = new Vector2(0.5f, 0.5f);
            heroRect.sizeDelta = new Vector2(CardSize.x - 4f, HeroHeight);
            heroRect.anchoredPosition = new Vector2(Centre.x, top - 2f - HeroHeight * 0.5f);
            _hero = heroObject.AddComponent<RawImage>();
            _hero.raycastTarget = false;

            float textX = left + 60f + TextWidth * 0.5f;
            _tagBar = UiKit.Panel(p, "MarcaCategoria", new Vector2(left + 60f + 5f, top - 62f), new Vector2(10f, 34f), UiTheme.Gold);
            _tag = UiKit.Label(p, "Categoria", new Vector2(left + 60f + 30f + 240f, top - 62f), new Vector2(480f, 40f), string.Empty, 28, UiTheme.Gold, TextAnchor.MiddleLeft);
            _tag.fontStyle = FontStyle.Bold;
            _who = UiKit.Label(p, "Protagonista", new Vector2(textX, top - 118f), new Vector2(TextWidth, 50f), string.Empty, 38, UiTheme.Gold, TextAnchor.MiddleLeft);
            _who.fontStyle = FontStyle.Bold;
            _title = UiKit.Label(p, "Titular", new Vector2(textX, top - 245f), new Vector2(TextWidth, 190f), string.Empty, 76, UiTheme.Text, TextAnchor.MiddleLeft);
            _title.fontStyle = FontStyle.Bold;
            _body = UiKit.Label(p, "Descripcion", new Vector2(textX, top - TextBottom - EventBodyHeight * 0.5f), new Vector2(TextWidth, EventBodyHeight), string.Empty, 28, UiTheme.Body, TextAnchor.UpperLeft);
            _body.supportRichText = true;
            _shirt = new SponsorShirt(p, new Vector2(Centre.x + 450f, top - 330f), 2.2f);

            for (int i = 0; i < Rows; i++)
            {
                float x = Centre.x + (i - 1) * OptionStep;
                _rowEdge[i] = UiArt.Shape(UiKit.Panel(p, "BordeFila" + i, new Vector2(x, OptionY), new Vector2(OptionWidth + 4f, OptionHeight + 4f), UiTheme.Line), UiArt.Chamfer);
                _row[i] = UiKit.Button(p, "Fila" + i, new Vector2(x, OptionY), new Vector2(OptionWidth, OptionHeight), string.Empty, 20, UiTheme.Panel);
                _badge[i] = UiKit.Panel(p, "Numero" + i, new Vector2(x - OptionWidth * 0.5f + 42f, OptionY + OptionHeight * 0.5f - 40f), new Vector2(40f, 40f), UiTheme.Gold, true);
                _rowNumber[i] = UiKit.Label(p, "TextoNumero" + i, _badge[i].rectTransform.anchoredPosition, new Vector2(40f, 40f), (i + 1).ToString(), 26, UiTheme.OnAccent);
                _rowNumber[i].fontStyle = FontStyle.Bold;
                _rowTitle[i] = UiKit.Label(p, "TituloFila" + i, new Vector2(x + 28f, OptionY + OptionHeight * 0.5f - 40f), new Vector2(OptionWidth - 110f, 64f), string.Empty, 25, UiTheme.Text, TextAnchor.MiddleLeft);
                _rowTitle[i].fontStyle = FontStyle.Bold;
                _rowHint[i] = UiKit.Label(p, "PistaFila" + i, new Vector2(x, OptionY - 32f), new Vector2(OptionWidth - 30f, 92f), string.Empty, 19, UiTheme.TextDim, TextAnchor.UpperLeft);
                _rowHint[i].supportRichText = true;
            }

            _pick = UiKit.Label(p, "Elegir", new Vector2(left + 60f + 300f, 215f), new Vector2(640f, 44f), Locale.Get("event.pick"), 26, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _resolve = UiKit.Button(p, "Resolver", new Vector2(Centre.x + CardSize.x * 0.5f - 60f - 200f, 215f), new Vector2(400f, 86f), Locale.Get("event.resolve"), 36, UiTheme.Gold);
            _resolve.Label.color = UiTheme.OnAccent;
            _resolve.Label.fontStyle = FontStyle.Bold;
        }

        // Alto de la descripción: crece hacia abajo desde el pie del titular, sin subir encima de él.
        private void SetBodyHeight(float height)
        {
            RectTransform rect = _body.rectTransform;
            rect.sizeDelta = new Vector2(TextWidth, height);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, Centre.y + CardSize.y * 0.5f - TextBottom - height * 0.5f);
        }

        private static string NameOf(Player pl) => pl == null ? string.Empty : (pl.FirstName + " " + pl.LastName).Trim();

        // «J. PÉREZ»: inicial del nombre y apellido, como en los titulares.
        private static string Headline(Player pl)
        {
            if (pl == null)
            {
                return string.Empty;
            }

            string last = (pl.LastName ?? string.Empty).Trim();
            return (string.IsNullOrEmpty(pl.FirstName) ? last : pl.FirstName.Trim().Substring(0, 1) + ". " + last).ToUpperInvariant();
        }

        private static string Highlight(string text) => "<b><color=#" + ColorUtility.ToHtmlStringRGB(UiTheme.Gold) + ">" + text + "</color></b>";

        // Arma la ilustración del evento y se la pone a la tarjeta (la textura anterior se libera).
        private void ShowHero(string artId, Color team)
        {
            ArtCanvas art = EventArt.Draw(artId, CardColor, team);
            if (_heroTexture != null)
            {
                UnityEngine.Object.Destroy(_heroTexture);
            }

            _heroTexture = new Texture2D(EventArt.Width, EventArt.Height, TextureFormat.RGBA32, false) { name = "Evento" + artId, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            _heroTexture.LoadRawTextureData(art.ToRgba());
            _heroTexture.Apply(false, true);
            _hero.texture = _heroTexture;
        }

        private void ReleaseHero()
        {
            if (_heroTexture != null)
            {
                UnityEngine.Object.Destroy(_heroTexture);
                _heroTexture = null;
                _hero.texture = null;
            }
        }

        /// <summary>Muestra un evento inesperado y bloquea la pantalla hasta resolverlo.</summary>
        /// <param name="pending">Evento pendiente con sus jugadores.</param>
        public void ShowEvent(PendingEvent pending)
        {
            _event = pending;
            _notice = null;
            _selected = -1;
            _edge.color = UiTheme.Gold;
            string id = pending.Definition.id;
            Color team = KitColors.From(TeamOf(Data.Club(Data.UserClubId)).Home).Shirt;
            ShowHero(id, team);
            _tagBar.color = UiTheme.Gold;
            _tag.text = Locale.Get("event." + id + ".tag");
            string who = Headline(pending.Player1);
            if (pending.Player2 != null)
            {
                who += "  Y  " + Headline(pending.Player2);
            }

            _who.text = who;
            _title.text = Locale.Get("event." + id + ".title");
            _body.text = Locale.Get("event." + id + ".desc").Replace("{PLAYER_NAME}", Highlight(NameOf(pending.Player1))).Replace("{PLAYER_2_NAME}", Highlight(NameOf(pending.Player2)));
            SetBodyHeight(EventBodyHeight);
            _shirt.Root.SetActive(false);
            for (int i = 0; i < Rows; i++)
            {
                bool has = i < pending.Definition.options.Count;
                SetRow(i, has);
                if (has)
                {
                    EventOption option = pending.Definition.options[i];
                    _rowTitle[i].text = Locale.Get("event." + id + ".opt." + option.id);
                    _rowHint[i].text = HintText(option, pending);
                }
            }

            _resolve.Label.text = Locale.Get("event.resolve");
            SetVisible(true);
        }

        private void SetRow(int i, bool on)
        {
            _row[i].SetVisible(on);
            _rowEdge[i].gameObject.SetActive(on);
            _badge[i].gameObject.SetActive(on);
            _rowNumber[i].gameObject.SetActive(on);
            _rowTitle[i].gameObject.SetActive(on);
            _rowHint[i].gameObject.SetActive(on);
        }

        /// <summary>Muestra el popup crítico de contrato rescindido: el detalle de las penalidades y la camiseta con el pecho vacío.</summary>
        /// <param name="notice">Aviso de la rescisión.</param>
        public void ShowRescission(RescissionNotice notice)
        {
            _notice = notice;
            _event = null;
            _selected = -1;
            _edge.color = UiTheme.Danger;
            Color team = KitColors.From(TeamOf(Data.Club(Data.UserClubId)).Home).Shirt;
            ShowHero("rescission", team);
            _tagBar.color = UiTheme.Danger;
            _tag.text = Locale.Get("sponsor.rescinded.tag");
            _who.text = string.Empty;
            _title.text = Locale.Get("sponsor.rescinded.title");
            _body.text = string.Format(System.Globalization.CultureInfo.InvariantCulture, Locale.Get("sponsor.rescinded.body"), notice.SponsorName,
                Locale.Get("sponsor.challenge." + notice.ChallengeId), CareerText.Money(notice.LostBonus), notice.Penalty);
            SetBodyHeight(NoticeBodyHeight);
            for (int i = 0; i < Rows; i++)
            {
                SetRow(i, false);
            }

            KitData kit = KitData.FromDefinition(TeamOf(Data.Club(Data.UserClubId)).Home); // sin texto: el pecho queda vacío
            _shirt.Set(KitColors.From(TeamOf(Data.Club(Data.UserClubId)).Home), kit);
            _shirt.Root.SetActive(true);
            _resolve.Label.text = Locale.Get("sponsor.rescinded.ok");
            SetVisible(true);
        }

        private static string Paint(string text, bool good) => "<color=#" + ColorUtility.ToHtmlStringRGB(good ? UiTheme.AccentText : UiTheme.Danger) + ">" + text + "</color>";

        private static string Signed(float value) => (value > 0f ? "+" : "-") + Mathf.Abs(Mathf.RoundToInt(value)).ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// Impacto de una decisión, con los números: indicadores de gestión en la primera línea y consecuencias sobre jugadores, partidos y caja en la segunda.
        /// En verde lo que conviene y en rojo lo que perjudica (más suspensión o riesgo de lesión es malo aunque el número sea positivo).
        /// </summary>
        private string HintText(EventOption option, PendingEvent pending)
        {
            EventEffect e = option.effect;
            var indicators = new System.Collections.Generic.List<string>();
            var others = new System.Collections.Generic.List<string>();
            if (e.respect != 0f) { indicators.Add(Paint(Locale.Get("event.eff.respect") + " " + Signed(e.respect), e.respect > 0f)); }
            if (e.trust != 0f) { indicators.Add(Paint(Locale.Get("event.eff.trust") + " " + Signed(e.trust), e.trust > 0f)); }
            if (e.management != 0f) { indicators.Add(Paint(Locale.Get("event.eff.management") + " " + Signed(e.management), e.management > 0f)); }
            string who = Locale.Get("event.eff.target." + (e.target ?? "PLAYER").ToLowerInvariant());
            if (e.morale != 0f) { others.Add(Paint(Locale.Get("event.eff.morale") + " " + who + " " + Signed(e.morale), e.morale > 0f)); }
            if (e.energyPercent != 0f) { others.Add(Paint(Locale.Get("event.eff.energy") + " " + who + " " + Signed(e.energyPercent) + "%", e.energyPercent > 0f)); }
            if (e.suspendMatches != 0) { others.Add(Paint(CareerText.Format("event.eff.suspension", e.suspendMatches), false)); }
            if (e.injuryRisk != 0f) { others.Add(Paint(CareerText.Format("event.eff.injury", Mathf.RoundToInt(e.injuryRisk * 100f)), e.injuryRisk < 0f)); }
            if (e.budget != 0L) { others.Add(Paint(Locale.Get("event.eff.budget") + " " + (e.budget > 0L ? "+" : "-") + CareerText.Money(System.Math.Abs(Session.Sponsors.Money(e.budget))), e.budget > 0L)); }
            var lines = new System.Collections.Generic.List<string>();
            if (indicators.Count > 0) { lines.Add(string.Join("   ", indicators)); }
            if (others.Count > 0) { lines.Add(string.Join("   ", others)); }
            return lines.Count == 0 ? Locale.Get("event.eff.none") : string.Join("\n", lines);
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            bool isEvent = _event != null;
            for (int i = 0; i < Rows && isEvent; i++)
            {
                bool on = i == _selected;
                _row[i].Background.color = on ? UiTheme.Selected : UiTheme.Panel;
                _rowEdge[i].color = on ? UiTheme.Gold : UiTheme.Line;
                _rowTitle[i].color = on ? UiTheme.Gold : UiTheme.Text;
                _badge[i].color = on ? UiTheme.Gold : UiTheme.TextMuted;
            }

            if (isEvent)
            {
                _resolve.Label.text = Locale.Get("event.resolve");
            }

            bool waiting = isEvent && _selected < 0;
            _pick.gameObject.SetActive(waiting);
            _resolve.Background.color = waiting ? UiTheme.Button : isEvent ? UiTheme.Gold : UiTheme.Danger;
            _resolve.Label.color = waiting ? UiTheme.TextMuted : UiTheme.OnAccent;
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
            ReleaseHero();
            _shirt.Root.SetActive(false);
            SetVisible(false);
            Closed?.Invoke();
        }
    }
}
