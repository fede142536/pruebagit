using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Barra de precisión de los penales y los tiros libres (D-309): la aguja corre mientras el que patea toma carrera y hay que frenarla en el verde. Al
    /// frenarla dice cómo salió. Solo mueve la aguja; los colores se acomodan una vez por remate.
    /// </summary>
    public sealed class PrecisionMeter
    {
        private const float Width = 860f, Height = 46f, Y = 78f, Frame = 5f, NeedleWidth = 10f, NeedleOver = 16f, TextUp = 46f;
        private const float ResultSeconds = 1.1f;
        private static readonly Color Off = new Color(0.62f, 0.16f, 0.13f, 0.96f), Near = new Color(0.93f, 0.7f, 0.2f, 0.98f), Good = new Color(0.2f, 0.85f, 0.36f, 1f);

        private readonly GameObject _root;
        private readonly RectTransform _near, _good, _needle;
        private readonly Image _needleImage;
        private readonly Text _text;
        private readonly string _help, _green, _early, _late;
        private float _shownSpot = -1f, _result, _missRange;
        private int _said = -1;

        /// <summary>Crea la barra (oculta).</summary>
        /// <param name="parent">Lienzo del partido.</param>
        public PrecisionMeter(Transform parent)
        {
            Image frame = UiKit.Panel(parent, "BarraPrecision", new Vector2(960f, Y), new Vector2(Width + Frame * 2f, Height + Frame * 2f), new Color(0.02f, 0.03f, 0.07f, 0.92f));
            _root = frame.gameObject;
            Transform t = frame.transform;
            UiKit.Panel(t, "Lejos", new Vector2(Frame + Width * 0.5f, Frame + Height * 0.5f), new Vector2(Width, Height), Off);
            _near = UiKit.Panel(t, "Cerca", Vector2.zero, new Vector2(1f, Height), Near).rectTransform;
            _good = UiKit.Panel(t, "Verde", Vector2.zero, new Vector2(1f, Height), Good).rectTransform;
            _needleImage = UiKit.Panel(t, "Aguja", Vector2.zero, new Vector2(NeedleWidth, Height + NeedleOver * 2f), Color.white);
            _needle = _needleImage.rectTransform;
            _text = UiKit.Label(t, "Texto", new Vector2(Frame + Width * 0.5f, Frame + Height + TextUp), new Vector2(Width, 56f), string.Empty, 38, Color.white);
            _text.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
            _help = Locale.Get("precision.help");
            _green = Locale.Get("precision.green");
            _early = Locale.Get("precision.early");
            _late = Locale.Get("precision.late");
            _root.SetActive(false);
        }

        /// <summary>Muestra la barra del remate en curso, o la esconde.</summary>
        /// <param name="bar">Barra del motor.</param>
        /// <param name="running">El que patea está tomando carrera.</param>
        /// <param name="lead">Cuánto adelantar la aguja (fracción de la barra): lo que tarda el toque en llegar al juego.</param>
        /// <param name="missRange">Distancia al verde con la que el desvío es el máximo.</param>
        /// <param name="deltaTime">Tiempo real del fotograma.</param>
        public void Update(in PrecisionBar bar, bool running, float lead, float missRange, float deltaTime)
        {
            bool live = running && bar.Visible;
            _result = live && !bar.Struck ? ResultSeconds : bar.Visible ? _result - deltaTime : 0f;
            bool show = live || _result > 0f;
            if (_root.activeSelf != show)
            {
                _root.SetActive(show);
                _said = -1;
            }

            if (!show)
            {
                _shownSpot = -1f;
                return;
            }

            if (_shownSpot != bar.Spot)
            {
                _shownSpot = bar.Spot;
                _missRange = missRange;
                Zone(_near, bar.Spot, bar.Half + _missRange * 0.5f);
                Zone(_good, bar.Spot, bar.Half);
            }

            bool done = bar.Struck || !live;
            float at = Mathf.Clamp01(done ? bar.Needle : bar.Needle > 0f ? bar.Needle + lead : 0f);
            _needle.anchoredPosition = new Vector2(Frame + at * Width, Frame + Height * 0.5f);
            int say = !done ? 0 : bar.Miss == 0f ? 1 : bar.Miss < 0f ? 2 : 3;
            if (say != _said)
            {
                _said = say;
                _text.text = say == 0 ? _help : say == 1 ? _green : say == 2 ? _early : _late;
                Color tint = say == 0 ? Color.white : say == 1 ? Good : Mathf.Abs(bar.Miss) < 0.5f ? Near : UiTheme.Danger;
                _text.color = tint;
                _needleImage.color = say == 1 ? new Color(0.85f, 1f, 0.88f) : Color.white;
            }
        }

        /// <summary>La esconde ya (pausa, repetición o fin del partido).</summary>
        public void Hide()
        {
            _result = 0f;
            _shownSpot = -1f;
            _root.SetActive(false);
        }

        private static void Zone(RectTransform zone, float middle, float half)
        {
            float from = Mathf.Clamp01(middle - half), to = Mathf.Clamp01(middle + half);
            zone.sizeDelta = new Vector2((to - from) * Width, Height);
            zone.anchoredPosition = new Vector2(Frame + (from + to) * 0.5f * Width, Frame + Height * 0.5f);
        }
    }
}
