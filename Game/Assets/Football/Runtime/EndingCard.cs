using Football.Core.Data;
using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// El cartel del final del partido: una franja al pie con los dos escudos, los nombres, el resultado y, abajo, lo que tuvo de especial («¡Sobre la hora!», «El clásico es de Boca»).
    /// Se crea una vez; solo presenta, no toca el motor.
    /// </summary>
    public sealed class EndingCard
    {
        private static readonly Color Dim = new Color(0.04f, 0.06f, 0.09f, 0.9f), Gold = new Color(1f, 0.82f, 0.3f), Soft = new Color(0.92f, 0.95f, 0.97f), Grey = new Color(0.72f, 0.78f, 0.83f);
        private const float CenterX = 960f, CenterY = 142f, Width = 1180f, Height = 148f, StripeHeight = 8f, CrestSize = 128f, CrestInset = 88f, NameWidth = 330f, NameInset = 338f, ScoreWidth = 230f;
        private const float RowY = 22f, RowHeight = 78f, PhraseY = -44f, PhraseHeight = 46f, PhraseWidth = 860f, SlideSeconds = 0.35f, SlideDrop = 320f;
        private const int NameFont = 40, ScoreFont = 72, PhraseFont = 34;

        private readonly GameObject _root;
        private readonly RectTransform _rect;
        private readonly ClubCrest _hostCrest, _guestCrest;
        private readonly Text _host, _guest, _score, _phrase;
        private readonly Image _hostStripe, _guestStripe;
        private float _shown;

        /// <summary>Crea los elementos (ocultos).</summary>
        /// <param name="parent">Área de diseño del lienzo del partido.</param>
        public EndingCard(Transform parent)
        {
            _root = new GameObject("CartelDelFinal", typeof(RectTransform));
            _root.transform.SetParent(parent, false);
            _rect = (RectTransform)_root.transform;
            _rect.anchorMin = _rect.anchorMax = Vector2.zero;
            _rect.pivot = Vector2.zero;
            _rect.sizeDelta = UiKit.Reference;
            Transform r = _root.transform;
            float half = Width * 0.5f, stripeY = CenterY + (Height - StripeHeight) * 0.5f;
            UiKit.Panel(r, "Fondo", new Vector2(CenterX, CenterY), new Vector2(Width, Height), Dim);
            _hostStripe = UiKit.Panel(r, "FranjaLocal", new Vector2(CenterX - half * 0.5f, stripeY), new Vector2(half, StripeHeight), Color.white);
            _guestStripe = UiKit.Panel(r, "FranjaVisitante", new Vector2(CenterX + half * 0.5f, stripeY), new Vector2(half, StripeHeight), Color.white);
            _hostCrest = new ClubCrest(r, new Vector2(CenterX - half + CrestInset, CenterY), CrestSize);
            _guestCrest = new ClubCrest(r, new Vector2(CenterX + half - CrestInset, CenterY), CrestSize);
            _host = UiKit.Label(r, "Local", new Vector2(CenterX - half + NameInset, CenterY + RowY), new Vector2(NameWidth, RowHeight), string.Empty, NameFont, Soft, TextAnchor.MiddleCenter);
            _guest = UiKit.Label(r, "Visitante", new Vector2(CenterX + half - NameInset, CenterY + RowY), new Vector2(NameWidth, RowHeight), string.Empty, NameFont, Soft, TextAnchor.MiddleCenter);
            _score = UiKit.Label(r, "Resultado", new Vector2(CenterX, CenterY + RowY), new Vector2(ScoreWidth, RowHeight), string.Empty, ScoreFont, Color.white, TextAnchor.MiddleCenter);
            _score.font = UiArt.Title;
            _phrase = UiKit.Label(r, "Frase", new Vector2(CenterX, CenterY + PhraseY), new Vector2(PhraseWidth, PhraseHeight), string.Empty, PhraseFont, Gold, TextAnchor.MiddleCenter);
            _phrase.font = UiArt.Title;
            _root.SetActive(false);
        }

        /// <summary>Prepara el cartel (sigue oculto).</summary>
        /// <param name="host">Dueño de casa: va a la izquierda.</param>
        /// <param name="hostKit">Su camiseta.</param>
        /// <param name="guest">Visitante.</param>
        /// <param name="guestKit">Su camiseta.</param>
        /// <param name="score">Resultado, con el local primero.</param>
        /// <param name="phrase">Lo que tuvo de especial.</param>
        /// <param name="happy">El equipo de la persona terminó contento: la frase va en dorado.</param>
        public void Set(TeamDefinition host, KitColors hostKit, TeamDefinition guest, KitColors guestKit, string score, string phrase, bool happy)
        {
            _hostCrest.Set(host);
            _guestCrest.Set(guest);
            _host.text = host.Name.ToUpperInvariant();
            _guest.text = guest.Name.ToUpperInvariant();
            _score.text = score;
            _phrase.text = phrase;
            _phrase.color = happy ? Gold : Grey;
            UiKit.FitToBox(_host);
            UiKit.FitToBox(_guest);
            UiKit.FitToBox(_score);
            UiKit.FitToBox(_phrase);
            _hostStripe.color = hostKit.Shirt;
            _guestStripe.color = guestKit.Shirt;
            _shown = 0f;
        }

        /// <summary>Muestra u oculta el cartel, que entra desde abajo.</summary>
        /// <param name="show">Tiene que verse.</param>
        /// <param name="deltaTime">Segundos.</param>
        public void Update(bool show, float deltaTime)
        {
            _shown = Mathf.MoveTowards(_shown, show ? 1f : 0f, deltaTime / SlideSeconds);
            if (_root.activeSelf != _shown > 0f)
            {
                _root.SetActive(_shown > 0f);
            }

            float up = 1f - _shown;
            _rect.anchoredPosition = new Vector2(0f, -SlideDrop * up * up);
        }

        /// <summary>Lo oculta ya.</summary>
        public void Hide()
        {
            _shown = 0f;
            _root.SetActive(false);
        }

        /// <summary>Lo que se dice de este final, visto desde el equipo de la persona (el 0 del motor).</summary>
        /// <param name="ending">Cómo terminó.</param>
        /// <param name="own">Nombre del equipo de la persona.</param>
        /// <param name="rival">Nombre del rival.</param>
        public static string Phrase(in MatchEnding ending, string own, string rival)
        {
            if (ending.Winner < 0 && ending.LastWord < 0)
            {
                return Locale.Get("ending.draw");
            }

            bool good = ending.Winner == 0 || ending.LastWord == 0;
            string winner = (good ? own : rival).ToUpperInvariant();
            string key;
            switch (ending.Reason)
            {
                case EndingReason.Shootout: key = "ending.shootout"; break;
                case EndingReason.LastMinute: key = ending.Winner < 0 ? "ending.late_draw" : "ending.late"; break;
                case EndingReason.Comeback: key = "ending.comeback"; break;
                case EndingReason.Classic: key = "ending.classic"; break;
                case EndingReason.Knockout: key = "ending.knockout"; break;
                case EndingReason.Rout: key = "ending.rout"; break;
                default: return CareerText.Format("ending.plain", winner);
            }

            return CareerText.Format(key + (good ? "_won" : "_lost"), winner);
        }
    }
}
