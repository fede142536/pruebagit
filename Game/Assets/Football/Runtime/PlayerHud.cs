using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Qué va a pasar si se suelta el botón ahora: da el color de la barra y la palabra que la acompaña.</summary>
    public enum ChargeZone
    {
        /// <summary>Un pase: más carga, más fuerza.</summary>
        Pass,
        /// <summary>Tiro rasante.</summary>
        ShotLow,
        /// <summary>Tiro a media altura.</summary>
        ShotMid,
        /// <summary>Tiro al ángulo.</summary>
        ShotHigh,
        /// <summary>Tiro que se va por arriba.</summary>
        ShotOver,
        /// <summary>Centro al primer palo.</summary>
        CrossNear,
        /// <summary>Centro al medio del arco.</summary>
        CrossMiddle,
        /// <summary>Centro al segundo palo.</summary>
        CrossFar
    }

    /// <summary>
    /// Barras bajo los pies del jugador controlado: carga del pase, el tiro o el centro, con lo que va a salir (rasante, al ángulo, se va alta;
    /// primer o segundo palo), y resistencia (se vacía al esprintar y se recupera al caminar). El rojo es solo el tiro que se va por arriba, y una
    /// marca muestra hasta dónde se puede cargar. Sin basura por fotograma.
    /// </summary>
    public sealed class PlayerHud
    {
        private const float BarWidth = 110f;
        private const float PowerHeight = 12f;
        private const float StaminaHeight = 6f;
        private const float PowerOffset = 56f;   // debajo del nombre
        private const float StaminaOffset = 70f;
        private const float WordOffset = 92f;
        private const float MarkWidth = 4f, MarkHeight = 24f;
        private const int WordSize = 30;
        private const int AboveButtons = 11; // la carga se lee aunque el jugador quede debajo de los botones
        private const float WordPale = 0.6f; // el color de la zona aclarado: se lee sobre el césped
        private const float StaminaShowBelow = 0.98f; // con la resistencia llena no se muestra

        private static readonly Color Low = new Color(0.25f, 0.85f, 0.3f);
        private static readonly Color Mid = new Color(1f, 0.85f, 0.2f);
        private static readonly Color High = new Color(0.95f, 0.25f, 0.2f);
        private static readonly Color Back = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color StaminaColor = new Color(0.35f, 0.75f, 1f);

        private readonly Canvas _canvas, _charge;
        private readonly RectTransform _powerBack, _powerFill, _staminaBack, _staminaFill;
        private readonly Image _powerImage;
        private readonly RectTransform _mark;
        private readonly Text _word;
        private readonly string[] _words = new string[(int)ChargeZone.CrossFar + 1];
        private ChargeZone _said = ChargeZone.Pass;

        /// <summary>Color de la barra en cada zona: el rojo queda para el tiro que se va por arriba.</summary>
        /// <param name="zone">Qué va a salir.</param>
        /// <param name="charge">Carga (0..1).</param>
        public static Color ColorOf(ChargeZone zone, float charge) => zone == ChargeZone.ShotOver ? High : zone == ChargeZone.ShotHigh ? Mid
            : zone == ChargeZone.Pass ? Color.Lerp(Low, Mid, charge) : Low;

        /// <summary>Crea las barras (ocultas).</summary>
        public PlayerHud(Transform parent)
        {
            _canvas = UiKit.CreateCanvas("BarrasJugadorUI", parent, 9);
            _charge = UiKit.CreateCanvas("CargaUI", parent, AboveButtons);
            _powerBack = Bar(_charge, "FondoPotencia", PowerHeight, Back, out _);
            _powerFill = Bar(_charge, "Potencia", PowerHeight, Low, out _powerImage);
            _mark = Bar(_charge, "MarcaTravesano", MarkHeight, Color.white, out _);
            _word = UiKit.Label(_charge.transform, "PalabraCarga", Vector2.zero, new Vector2(320f, 36f), string.Empty, WordSize, Color.white, TextAnchor.MiddleCenter, false);
            var outline = _word.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            _word.gameObject.SetActive(false);
            for (int i = 1; i < _words.Length; i++)
            {
                _words[i] = Locale.Get("mx.charge." + i);
            }

            _staminaBack = Bar(_canvas, "FondoResistencia", StaminaHeight, Back, out _);
            _staminaFill = Bar(_canvas, "Resistencia", StaminaHeight, StaminaColor, out _);
            _canvas.gameObject.SetActive(false);
            _charge.gameObject.SetActive(false);
        }

        private static RectTransform Bar(Canvas canvas, string name, float height, Color color, out Image image)
        {
            image = UiKit.Panel(canvas.transform, name, Vector2.zero, new Vector2(BarWidth, height), color);
            var rect = (RectTransform)image.transform;
            rect.pivot = new Vector2(0f, 0.5f); // crece hacia la derecha desde el borde izquierdo
            rect.gameObject.SetActive(false);
            return rect;
        }

        /// <summary>Muestra u oculta todo. Al ocultar, las barras se apagan: si no, al volver reaparecía la del último fotograma, suelta.</summary>
        public void SetVisible(bool visible)
        {
            if (!visible)
            {
                Clear();
            }

            if (_canvas.gameObject.activeSelf != visible)
            {
                _canvas.gameObject.SetActive(visible);
                _charge.gameObject.SetActive(visible);
            }
        }

        /// <summary>Apaga todas las barras hasta el próximo <see cref="Update"/> (pausa, menús y animaciones).</summary>
        public void Clear()
        {
            Place(_staminaBack, false, Vector2.zero, 0f, 0f);
            Place(_staminaFill, false, Vector2.zero, 0f, 0f);
            Place(_powerBack, false, Vector2.zero, 0f, 0f);
            Place(_powerFill, false, Vector2.zero, 0f, 0f);
            Place(_mark, false, Vector2.zero, 0f, 0f);
            Say(ChargeZone.Pass, Vector2.zero, 0f);
        }

        /// <summary>Actualiza las barras para este fotograma.</summary>
        /// <param name="view">Vista del partido (posición en pantalla).</param>
        /// <param name="player">Jugador controlado, o -1.</param>
        /// <param name="charge">Carga de pase o tiro de 0 a 1 (0 = no se está cargando).</param>
        /// <param name="zone">Qué va a salir con esa carga.</param>
        /// <param name="limit">Carga desde la que el tiro se va por arriba (la marca de la barra); 0 si no es un tiro.</param>
        /// <param name="stamina">Resistencia del jugador de 0 a 1.</param>
        public void Update(MatchView view, int player, float charge, ChargeZone zone, float limit, float stamina)
        {
            Vector3 screen = default;
            bool onScreen = player >= 0 && view.FeetOnScreen(player, out screen);
            float scale = UiKit.Scale;
            var feet = new Vector2(screen.x / scale - BarWidth * 0.5f, screen.y / scale);

            bool showPower = onScreen && charge > 0f;
            Place(_powerBack, showPower, feet - new Vector2(0f, PowerOffset), BarWidth, PowerHeight);
            Place(_powerFill, showPower, feet - new Vector2(0f, PowerOffset), BarWidth * charge, PowerHeight);
            Place(_mark, showPower && limit > 0f, feet + new Vector2(BarWidth * limit - MarkWidth * 0.5f, -PowerOffset), MarkWidth, MarkHeight);
            if (showPower)
            {
                _powerImage.color = ColorOf(zone, charge);
            }

            Say(showPower ? zone : ChargeZone.Pass, feet + new Vector2(BarWidth * 0.5f, -WordOffset), charge);

            bool showStamina = onScreen && stamina < StaminaShowBelow;
            Place(_staminaBack, showStamina, feet - new Vector2(0f, StaminaOffset), BarWidth, StaminaHeight);
            Place(_staminaFill, showStamina, feet - new Vector2(0f, StaminaOffset), BarWidth * Mathf.Clamp01(stamina), StaminaHeight);
        }

        private void Say(ChargeZone zone, Vector2 at, float charge)
        {
            bool show = zone != ChargeZone.Pass;
            if (_word.gameObject.activeSelf != show)
            {
                _word.gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            _word.rectTransform.anchoredPosition = at;
            if (zone != _said)
            {
                _said = zone;
                _word.text = _words[(int)zone];
                _word.color = Color.Lerp(ColorOf(zone, charge), Color.white, WordPale);
            }
        }

        private static void Place(RectTransform bar, bool show, Vector2 position, float width, float height)
        {
            if (bar.gameObject.activeSelf != show)
            {
                bar.gameObject.SetActive(show);
            }

            if (show)
            {
                bar.anchoredPosition = position;
                bar.sizeDelta = new Vector2(width, height);
            }
        }
    }
}
