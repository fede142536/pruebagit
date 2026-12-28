using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// El panel del VAR (D-334), al pie: a la izquierda el dibujo de la jugada (la línea del offside con las dos posiciones, el borde del área o la tarjeta en duda) y a la derecha
    /// qué se revisa y, después, la decisión. Se crea una vez; solo presenta, no toca el motor.
    /// </summary>
    public sealed class VarPanel
    {
        private const float CenterX = 960f, CenterY = 156f, Width = 1240f, Height = 236f, Edge = 8f, SlideSeconds = 0.25f, SlideDrop = 340f;
        private const float PitchX = 580f, PitchWidth = 440f, PitchHeight = 204f, Dot = 46f, LineWidth = 7f, PixelsPerMetre = 190f, MinGap = 9f, MaxGap = 130f;
        private const float TextX = 1185f, TextWidth = 740f, TagWidth = 130f, CardWidth = 82f, CardHeight = 118f, CardGap = 60f, BeatRate = 7f, SweepSeconds = 1.6f;
        private const int TitleFont = 40, WordFont = 62, DetailFont = 32, HintFont = 26;
        private static readonly Color Dim = new Color(0.03f, 0.05f, 0.1f, 0.95f), Grass = new Color(0.13f, 0.42f, 0.17f), GrassLight = new Color(0.16f, 0.48f, 0.2f), Soft = new Color(0.95f, 0.97f, 0.99f);
        private static readonly Color Blue = new Color(0.25f, 0.6f, 1f), Red = new Color(0.95f, 0.26f, 0.24f), Yes = new Color(0.36f, 0.92f, 0.5f), No = new Color(1f, 0.42f, 0.36f), Quiet = new Color(0.72f, 0.77f, 0.85f);

        private readonly GameObject _root;
        private readonly RectTransform _rect, _lineA, _lineB, _dotA, _dotB, _sweep;
        private readonly Image _stripe, _dotAImage, _dotBImage, _lineBImage, _yellow, _red;
        private readonly Text _title, _word, _detail, _hint, _measure;
        private VarReview _review;
        private float _shown, _time;
        private bool _said;

        /// <summary>El panel está en pantalla.</summary>
        public bool Visible => _root.activeSelf;

        /// <summary>Crea el panel (oculto).</summary>
        /// <param name="parent">Área de diseño del lienzo del partido.</param>
        public VarPanel(Transform parent)
        {
            _root = new GameObject("PanelDelVar", typeof(RectTransform));
            _root.transform.SetParent(parent, false);
            _rect = (RectTransform)_root.transform;
            _rect.anchorMin = _rect.anchorMax = _rect.pivot = Vector2.zero;
            _rect.sizeDelta = UiKit.Reference;
            Transform r = _root.transform;
            Panel(r, "Fondo", new Vector2(CenterX, CenterY), new Vector2(Width, Height), Dim);
            _stripe = Panel(r, "Franja", new Vector2(CenterX, CenterY + (Height - Edge) * 0.5f), new Vector2(Width, Edge), Blue);
            Panel(r, "Cancha", new Vector2(PitchX, CenterY - Edge * 0.5f), new Vector2(PitchWidth, PitchHeight), Grass);
            for (int i = 0; i < 3; i++)
            {
                Panel(r, "Corte" + i, new Vector2(PitchX - PitchWidth / 3f + i * PitchWidth / 3f - PitchWidth / 12f, CenterY - Edge * 0.5f), new Vector2(PitchWidth / 6f, PitchHeight), GrassLight);
            }

            _lineA = Panel(r, "LineaDefensa", Vector2.zero, new Vector2(LineWidth, PitchHeight), Blue).rectTransform;
            _lineBImage = Panel(r, "LineaAtaque", Vector2.zero, new Vector2(LineWidth, PitchHeight), Red);
            _lineB = _lineBImage.rectTransform;
            _dotAImage = Panel(r, "Defensor", Vector2.zero, new Vector2(Dot, Dot), Blue, true);
            _dotA = _dotAImage.rectTransform;
            _dotBImage = Panel(r, "Atacante", Vector2.zero, new Vector2(Dot, Dot), Red, true);
            _dotB = _dotBImage.rectTransform;
            _sweep = Panel(r, "Barrido", Vector2.zero, new Vector2(3f, PitchHeight), new Color(1f, 1f, 1f, 0.55f)).rectTransform;
            _yellow = Panel(r, "Amarilla", new Vector2(PitchX - CardGap, CenterY), new Vector2(CardWidth, CardHeight), CardBadges.Yellow);
            _red = Panel(r, "Roja", new Vector2(PitchX + CardGap, CenterY), new Vector2(CardWidth, CardHeight), CardBadges.Red);
            _measure = UiKit.Label(r, "Medida", new Vector2(PitchX, CenterY + 72f), new Vector2(PitchWidth, 48f), string.Empty, 36, Color.white);
            _measure.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
            float left = TextX - TextWidth * 0.5f;
            Text tag = UiKit.Label(Panel(r, "Etiqueta", new Vector2(left + TagWidth * 0.5f, CenterY + 74f), new Vector2(TagWidth, 54f), Blue).transform, "Var", new Vector2(TagWidth * 0.5f, 27f),
                new Vector2(TagWidth, 54f), Locale.Get("var.tag"), TitleFont, Color.white);
            tag.font = UiArt.Title;
            _title = UiKit.Label(r, "QueSeRevisa", new Vector2(left + TagWidth + 20f + (TextWidth - TagWidth - 20f) * 0.5f, CenterY + 74f), new Vector2(TextWidth - TagWidth - 20f, 54f), string.Empty, TitleFont, Soft, TextAnchor.MiddleLeft);
            _word = UiKit.Label(r, "Decision", new Vector2(TextX, CenterY + 4f), new Vector2(TextWidth, 74f), string.Empty, WordFont, Soft, TextAnchor.MiddleLeft);
            _word.font = UiArt.Title;
            _detail = UiKit.Label(r, "Detalle", new Vector2(TextX, CenterY - 52f), new Vector2(TextWidth, 44f), string.Empty, DetailFont, Soft, TextAnchor.MiddleLeft);
            _hint = UiKit.Label(r, "Ayuda", new Vector2(TextX, CenterY - 94f), new Vector2(TextWidth, 36f), Locale.Get("var.skip"), HintFont, Quiet, TextAnchor.MiddleLeft);
            _root.SetActive(false);
        }

        private static Image Panel(Transform parent, string name, Vector2 center, Vector2 size, Color color, bool circle = false)
        {
            Image image = UiKit.Panel(parent, name, center, size, color, circle);
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Empieza la revisión: dibuja la jugada y pregunta.</summary>
        /// <param name="review">Revisión del motor.</param>
        /// <param name="player">Jugador de la jugada.</param>
        /// <param name="attack">Color del que ataca.</param>
        /// <param name="defence">Color del que defiende.</param>
        public void Begin(in VarReview review, string player, Color attack, Color defence)
        {
            _review = review;
            _shown = _time = 0f;
            _said = false;
            _title.text = Locale.Get("var.about." + (int)review.Subject);
            _word.text = Locale.Get("var.checking");
            _word.color = Soft;
            _detail.text = player.ToUpperInvariant();
            _measure.text = string.Empty;
            _stripe.color = Blue;
            _dotAImage.color = defence;
            _dotBImage.color = attack;
            bool line = review.Subject == VarSubject.Offside || review.Subject == VarSubject.PenaltyPlace, cards = review.Subject == VarSubject.RedCard;
            _lineA.gameObject.SetActive(line);
            _lineB.gameObject.SetActive(false);
            _dotA.gameObject.SetActive(!cards);
            _dotB.gameObject.SetActive(!cards);
            _yellow.gameObject.SetActive(cards);
            _red.gameObject.SetActive(cards);
            _yellow.color = CardBadges.Yellow;
            _red.color = CardBadges.Red;
            _lineA.GetComponent<Image>().color = review.Subject == VarSubject.Offside ? Blue : Color.white;
            _sweep.gameObject.SetActive(!cards);
            float middle = PitchX - 20f, y = CenterY - 22f;
            Place(_lineA, middle, CenterY - Edge * 0.5f);
            Place(_dotA, middle - Dot * 0.5f - LineWidth, y + 14f);
            Place(_dotB, middle + (review.Subject == VarSubject.PenaltyFoul ? Dot * 0.45f : 0f), y - 38f);
        }

        /// <summary>La decisión.</summary>
        /// <param name="word">En dos palabras.</param>
        /// <param name="detail">Por qué.</param>
        /// <param name="good">Se cobra (verde) o se borra (rojo).</param>
        public void Verdict(string word, string detail, bool good)
        {
            _said = true;
            _word.text = word;
            _word.color = _stripe.color = good ? Yes : No;
            _detail.text = detail;
            UiKit.FitToBox(_word);
            UiKit.FitToBox(_detail);
            _sweep.gameObject.SetActive(false);
            float middle = PitchX - 20f, y = CenterY - 60f;
            switch (_review.Subject)
            {
                case VarSubject.Offside:
                    float gap = Mathf.Sign(_review.Margin) * Mathf.Clamp(Mathf.Abs(_review.Margin) * PixelsPerMetre, MinGap, MaxGap);
                    _lineB.gameObject.SetActive(true);
                    _lineBImage.color = Red;
                    Place(_lineB, middle + gap, CenterY - Edge * 0.5f);
                    Place(_dotB, middle + gap - Dot * 0.5f - LineWidth, y);
                    _measure.text = CareerText.Format("var.cm", Centimetres(_review.Margin));
                    break;
                case VarSubject.PenaltyPlace:
                    Place(_dotB, middle + (_review.Next.Kind == RestartKind.Penalty ? 1f : -1f) * Dot * 1.2f, y);
                    Place(_dotA, middle + (_review.Next.Kind == RestartKind.Penalty ? 1f : -1f) * Dot * 1.2f - Dot * 0.7f, y + 40f);
                    break;
                case VarSubject.PenaltyFoul:
                    Place(_dotB, middle + Dot * (_review.Overturned ? 1.4f : 0.3f), y + 22f);
                    break;
                default:
                    Image other = _review.Overturned ? _yellow : _red;
                    other.color = new Color(other.color.r, other.color.g, other.color.b, 0.12f);
                    break;
            }
        }

        /// <summary>Centímetros de una distancia, siempre positivos.</summary>
        /// <param name="metres">Distancia (m).</param>
        public static int Centimetres(float metres) => Mathf.RoundToInt(Mathf.Abs(metres) * 100f);

        private static void Place(RectTransform rect, float x, float y) => rect.anchoredPosition = new Vector2(x, y);

        /// <summary>Entra desde abajo; mientras se revisa, la línea barre la jugada y las tarjetas laten.</summary>
        /// <param name="deltaTime">Segundos.</param>
        public void Update(float deltaTime)
        {
            _root.SetActive(true);
            _time += deltaTime;
            _shown = Mathf.MoveTowards(_shown, 1f, deltaTime / SlideSeconds);
            float up = 1f - _shown;
            _rect.anchoredPosition = new Vector2(0f, -SlideDrop * up * up);
            if (_said)
            {
                return;
            }

            float wave = 0.5f - 0.5f * Mathf.Cos(_time * Mathf.PI / SweepSeconds);
            Place(_sweep, PitchX + (wave - 0.5f) * (PitchWidth - LineWidth), CenterY - Edge * 0.5f);
            if (_review.Subject == VarSubject.RedCard)
            {
                float beat = 0.5f + 0.5f * Mathf.Sin(_time * BeatRate);
                _yellow.color = new Color(CardBadges.Yellow.r, CardBadges.Yellow.g, CardBadges.Yellow.b, 0.35f + 0.65f * beat);
                _red.color = new Color(CardBadges.Red.r, CardBadges.Red.g, CardBadges.Red.b, 1f - 0.65f * beat);
            }
        }

        /// <summary>Lo oculta ya.</summary>
        public void Hide()
        {
            if (_root.activeSelf)
            {
                _root.SetActive(false);
            }
        }
    }
}
