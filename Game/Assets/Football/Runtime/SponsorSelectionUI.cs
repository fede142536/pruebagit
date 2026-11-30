using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Elección del sponsor de la temporada: tres tarjetas verticales (una por cada sponsor de la categoría del club) con su firma, su bono y sus dos desafíos con la prioridad de cada uno, y a la derecha
    /// una vista previa de la camiseta que se actualiza al elegir una tarjeta con el texto del sponsor estampado en el pecho. ATRÁS (abajo a la izquierda) sigue sin sponsor esta temporada;
    /// FIRMAR CONTRATO (abajo a la derecha) firma. Sin lógica de juego: la resuelve <see cref="SponsorManager"/>.
    /// </summary>
    public sealed class SponsorSelectionUI : CareerPage
    {
        private const int Cards = 3, ChallengesPerCard = 2;
        private const float CardWidth = 410f, CardHeight = 640f, CardY = 520f, FirstCardX = 270f, CardStep = 440f;
        private static readonly Vector2 PreviewCentre = new Vector2(1650f, 520f), PreviewSize = new Vector2(460f, 640f); // empieza a la derecha de la tarjeta 3 (que termina en x = 1355)

        private readonly Image[] _edge = new Image[Cards], _fill = new Image[Cards];
        private readonly UiButton[] _card = new UiButton[Cards];
        private readonly Text[] _name = new Text[Cards], _fee = new Text[Cards], _bonus = new Text[Cards];
        private readonly Text[,] _tag = new Text[Cards, ChallengesPerCard], _challenge = new Text[Cards, ChallengesPerCard];
        private readonly Text _title, _subtitle, _hint;
        private readonly UiButton _back, _sign;
        private readonly SponsorShirt _shirt;
        private readonly KitView _photo;
        private readonly Text _photoText;
        private const float PhotoChestShare = 0.30f; // el pecho está a un 30 % del alto de la foto, desde arriba
        private List<SponsorData> _offers = new List<SponsorData>();
        private int _selected = -1;

        /// <summary>Crea la pantalla (oculta).</summary>
        public SponsorSelectionUI(Transform root, ICareerHost host) : base(root, "Sponsor", host)
        {
            Transform p = Panel;
            _title = UiKit.Label(p, "Titulo", new Vector2(560f, 965f), new Vector2(900f, 70f), Locale.Get("sponsor.title"), 50, UiTheme.Text, TextAnchor.MiddleLeft);
            UiKit.Panel(p, "Acento", new Vector2(88f, 965f), new Vector2(8f, 60f), UiTheme.Accent);
            _subtitle = UiKit.Label(p, "Subtitulo", new Vector2(1250f, 965f), new Vector2(560f, 40f), string.Empty, 26, UiTheme.TextDim, TextAnchor.MiddleRight);
            for (int i = 0; i < Cards; i++)
            {
                float x = FirstCardX + i * CardStep;
                _fill[i] = UiTheme.Frame(p, "Tarjeta" + i, new Vector2(x, CardY), new Vector2(CardWidth, CardHeight));
                _edge[i] = UiTheme.FrameEdge(_fill[i]);
                _card[i] = UiKit.Button(p, "Elegir" + i, new Vector2(x, CardY), new Vector2(CardWidth - 8f, CardHeight - 8f), string.Empty, 10, new Color(0f, 0f, 0f, 0f));
                _name[i] = UiKit.Label(p, "Nombre" + i, new Vector2(x, CardY + 245f), new Vector2(CardWidth - 50f, 100f), string.Empty, 36, UiTheme.Text, TextAnchor.UpperLeft, false);
                _name[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                _fee[i] = UiKit.Label(p, "Firma" + i, new Vector2(x, CardY + 130f), new Vector2(CardWidth - 50f, 44f), string.Empty, 30, UiTheme.Accent, TextAnchor.MiddleLeft);
                _bonus[i] = UiKit.Label(p, "Bono" + i, new Vector2(x, CardY + 80f), new Vector2(CardWidth - 50f, 44f), string.Empty, 30, UiTheme.Gold, TextAnchor.MiddleLeft);
                for (int c = 0; c < ChallengesPerCard; c++)
                {
                    float y = CardY - 30f - c * 215f;
                    _tag[i, c] = UiKit.Label(p, "Prioridad" + i + c, new Vector2(x, y + 70f), new Vector2(CardWidth - 50f, 34f), string.Empty, 22, UiTheme.Amber, TextAnchor.MiddleLeft);
                    _challenge[i, c] = UiKit.Label(p, "Desafio" + i + c, new Vector2(x, y - 20f), new Vector2(CardWidth - 50f, 130f), string.Empty, 24, UiTheme.Body, TextAnchor.UpperLeft, false);
                    _challenge[i, c].horizontalOverflow = HorizontalWrapMode.Wrap;
                }
            }

            UiTheme.Frame(p, "Vista", PreviewCentre, PreviewSize);
            _shirt = new SponsorShirt(p, PreviewCentre + new Vector2(0f, 30f), 2.2f); // la camiseta con mangas mide ~190 de ancho sin escalar: así cabe en el marco
            _photo = new KitView(p, PreviewCentre + new Vector2(0f, 30f), new Vector2(PreviewSize.x - 40f, PreviewSize.y - 130f));
            _photoText = UiKit.Label(p, "TextoFoto", PreviewCentre, new Vector2(PreviewSize.x - 120f, 60f), string.Empty, 34, Color.white);
            _photoText.fontStyle = FontStyle.Bold;
            _photoText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _hint = UiKit.Label(p, "Ayuda", PreviewCentre + new Vector2(0f, -PreviewSize.y * 0.5f + 40f), new Vector2(PreviewSize.x - 40f, 50f), Locale.Get("sponsor.pick"), 24, UiTheme.TextDim);
            _back = UiKit.Button(p, "Atras", new Vector2(220f, 90f), new Vector2(300f, 84f), Locale.Get("sponsor.back"), 36, UiTheme.Button);
            _sign = UiKit.Button(p, "Firmar", new Vector2(1680f, 90f), new Vector2(440f, 84f), Locale.Get("sponsor.sign"), 34, UiTheme.Accent);
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible)
            {
                _selected = -1;
                _offers = Session.Sponsors.Offers();
            }

            base.SetVisible(visible);
        }

        private static Color PriorityColor(OpsPriority p) => p == OpsPriority.Critical ? UiTheme.Danger : p == OpsPriority.High ? UiTheme.Amber : UiTheme.PriorityLow;

        private static string PriorityText(OpsPriority p) => Locale.Get(p == OpsPriority.Critical ? "ops.priority.critical" : p == OpsPriority.High ? "ops.priority.high" : "ops.priority.low");

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            SponsorManager sponsors = Session.Sponsors;
            _subtitle.text = CareerText.Format("sponsor.subtitle", Locale.Get("sponsor.tier." + sponsors.PrestigeTier));
            for (int i = 0; i < Cards; i++)
            {
                bool has = i < _offers.Count;
                _card[i].SetVisible(has);
                _fill[i].transform.parent.gameObject.SetActive(true);
                _name[i].gameObject.SetActive(has);
                _fee[i].gameObject.SetActive(has);
                _bonus[i].gameObject.SetActive(has);
                for (int c = 0; c < ChallengesPerCard; c++)
                {
                    _tag[i, c].gameObject.SetActive(has);
                    _challenge[i, c].gameObject.SetActive(has);
                }

                if (!has)
                {
                    continue;
                }

                SponsorData s = _offers[i];
                bool on = i == _selected;
                _fill[i].color = on ? UiTheme.Selected : new Color(0.059f, 0.102f, 0.09f, 1f);
                _edge[i].color = on ? UiTheme.Accent : UiTheme.Line;
                _name[i].text = s.name.ToUpperInvariant();
                _name[i].color = on ? UiTheme.AccentText : UiTheme.Text;
                _fee[i].text = CareerText.Format("sponsor.sign_fee", CareerText.Money(sponsors.Money(s.signingFee)));
                _bonus[i].text = CareerText.Format("sponsor.bonus", CareerText.Money(sponsors.Money(s.completionBonus)));
                for (int c = 0; c < ChallengesPerCard && c < s.challenges.Count; c++)
                {
                    SponsorChallenge ch = s.challenges[c];
                    _tag[i, c].text = PriorityText(ch.PriorityEnum);
                    _tag[i, c].color = PriorityColor(ch.PriorityEnum);
                    _challenge[i, c].text = Locale.Get("sponsor.challenge." + ch.id);
                }
            }

            bool picked = _selected >= 0 && _selected < _offers.Count;
            var kit = KitData.FromDefinition(TeamOf(Data.Club(Data.UserClubId)).Home);
            kit.shirtText = picked ? _offers[_selected].shirtText : string.Empty;
            TeamDefinition mine = TeamOf(Data.Club(Data.UserClubId));
            _shirt.Set(KitColors.From(mine.Home), kit, mine);
            // Con la foto real de la camiseta (Assets/MisCamisetas) se muestra la foto con el nombre del sponsor encima del pecho; sin foto, la camiseta plana.
            _photo.Set(mine, false);
            bool photo = _photo.HasPhoto;
            _shirt.Root.SetActive(!photo);
            _photoText.gameObject.SetActive(photo && picked);
            if (photo && picked)
            {
                var textRect = _photoText.rectTransform;
                float top = PreviewCentre.y + 30f + (PreviewSize.y - 130f) * 0.5f;
                textRect.anchoredPosition = new Vector2(PreviewCentre.x, top - (PreviewSize.y - 130f) * PhotoChestShare);
                _photoText.text = _offers[_selected].shirtText;
                _photoText.color = UiTheme.Text;
            }

            _hint.text = picked ? _offers[_selected].name.ToUpperInvariant() : Locale.Get("sponsor.pick");
            _sign.Background.color = picked ? UiTheme.Accent : UiTheme.Button;
            _sign.Label.color = picked ? UiTheme.OnAccent : UiTheme.TextMuted;
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            for (int i = 0; i < Cards && i < _offers.Count; i++)
            {
                if (_card[i].Contains(p))
                {
                    _selected = i;
                    Refresh();
                    return;
                }
            }

            if (_back.Contains(p))
            {
                Session.Sponsors.Decline();
                Host.Open(CareerSection.Hub);
            }
            else if (_sign.Contains(p) && _selected >= 0 && _selected < _offers.Count)
            {
                SponsorData s = _offers[_selected];
                if (Session.Sponsors.Sign(s.id))
                {
                    Host.SetStatus(CareerText.Format("sponsor.signed", s.name));
                    Host.Open(CareerSection.Hub);
                }
            }
        }
    }
}
