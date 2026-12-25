using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Panel de cámara del partido: tipo de cámara y distancia. Va arriba y sin oscurecer la cancha, con el juego detenido, para ver el cambio al ajustarlo.
    /// Se abre con el botón de cámara (arriba a la derecha) o desde la pausa. Solo cambia los ajustes; la pantalla del partido los aplica.
    /// </summary>
    public sealed class CameraPanel
    {
        private const float ModeY = 930f, DistanceY = 845f, HintY = 783f, CenterY = 865f, // debajo del marcador, que si no tapa el primer tipo de cámara
             BarX = 850f, BarWidth = 420f, BarTouch = 70f;

        private readonly GameObject _root;
        private readonly UiButton[] _modes = new UiButton[GameSettings.CameraLabelKeys.Length];
        private readonly UiButton _closer, _farther, _done;
        private readonly Image _fill;
        private readonly Text _value;

        /// <summary>Crea el panel (oculto).</summary>
        /// <param name="parent">Área de diseño del partido.</param>
        public CameraPanel(Transform parent)
        {
            Image holder = UiKit.Panel(parent, "PanelCamara", UiKit.Reference * 0.5f, UiKit.Reference, Color.clear);
            _root = holder.gameObject;
            Transform t = holder.transform;
            UiArt.Shape(UiKit.Panel(t, "Fondo", new Vector2(960f, CenterY), new Vector2(1260f, 230f), UiTheme.Card), UiArt.Chamfer);
            for (int i = 0; i < _modes.Length; i++)
            {
                _modes[i] = UiKit.Button(t, "Tipo" + i, new Vector2(960f + (i - (_modes.Length - 1) * 0.5f) * 300f, ModeY), new Vector2(288f, 66f), GameSettings.CameraLabel(i), 26, UiTheme.Button);
            }

            UiKit.Label(t, "Distancia", new Vector2(455f, DistanceY), new Vector2(190f, 50f), Locale.Get("cam.distance"), 26, UiTheme.Text, TextAnchor.MiddleLeft);
            _closer = UiKit.Button(t, "Acercar", new Vector2(595f, DistanceY), new Vector2(70f, 66f), "−", 40, UiTheme.Button);
            UiKit.Panel(t, "Barra", new Vector2(BarX, DistanceY), new Vector2(BarWidth, 14f), UiTheme.Button);
            _fill = UiKit.Panel(t, "Relleno", new Vector2(BarX, DistanceY), new Vector2(BarWidth, 14f), UiTheme.Accent);
            _farther = UiKit.Button(t, "Alejar", new Vector2(1105f, DistanceY), new Vector2(70f, 66f), "+", 40, UiTheme.Button);
            _value = UiKit.Label(t, "Valor", new Vector2(1215f, DistanceY), new Vector2(120f, 50f), string.Empty, 28, UiTheme.Text);
            _done = UiKit.Button(t, "Listo", new Vector2(1430f, DistanceY), new Vector2(260f, 66f), Locale.Get("cam.done"), 30, UiTheme.Accent);
            _done.Label.color = UiTheme.OnAccent;
            UiKit.Label(t, "Ayuda", new Vector2(960f, HintY), new Vector2(1200f, 36f), Locale.Get("cam.hint"), 22, UiTheme.TextDim);
            _root.SetActive(false);
        }

        /// <summary>Está abierto.</summary>
        public bool Visible => _root.activeSelf;

        /// <summary>Lo abre con los valores actuales.</summary>
        /// <param name="settings">Ajustes.</param>
        public void Show(GameSettings settings)
        {
            _root.SetActive(true);
            Refresh(settings);
        }

        /// <summary>Lo cierra.</summary>
        public void Hide() => _root.SetActive(false);

        /// <summary>Procesa un puntero; devuelve verdadero si cambió un ajuste. La barra también se puede arrastrar.</summary>
        /// <param name="p">Posición en el área de diseño.</param>
        /// <param name="began">Acaba de tocar.</param>
        /// <param name="settings">Ajustes que se cambian.</param>
        /// <param name="done">Se tocó LISTO.</param>
        public bool Touch(Vector2 p, bool began, GameSettings settings, out bool done)
        {
            done = began && _done.Contains(p);
            int mode = settings.CameraMode, distance = settings.CameraDistance, last = GameSettings.CameraDistances.Length - 1;
            if (began)
            {
                for (int i = 0; i < _modes.Length; i++)
                {
                    if (_modes[i].Contains(p))
                    {
                        mode = i;
                    }
                }

                distance += _farther.Contains(p) ? 1 : _closer.Contains(p) ? -1 : 0;
            }

            if (Mathf.Abs(p.y - DistanceY) <= BarTouch * 0.5f && Mathf.Abs(p.x - BarX) <= BarWidth * 0.5f)
            {
                distance = Mathf.RoundToInt((p.x - BarX + BarWidth * 0.5f) / BarWidth * last);
            }

            distance = Mathf.Clamp(distance, 0, last);
            if (mode == settings.CameraMode && distance == settings.CameraDistance)
            {
                return false;
            }

            settings.CameraMode = mode;
            settings.CameraDistance = distance;
            Refresh(settings);
            return true;
        }

        private void Refresh(GameSettings settings)
        {
            for (int i = 0; i < _modes.Length; i++)
            {
                bool on = i == settings.CameraMode;
                _modes[i].Background.color = on ? UiTheme.Selected : UiTheme.Button;
                _modes[i].Label.color = on ? UiTheme.AccentStrong : UiTheme.Text;
            }

            float width = BarWidth * settings.CameraDistance / (GameSettings.CameraDistances.Length - 1f);
            _fill.rectTransform.sizeDelta = new Vector2(width, 14f);
            _fill.rectTransform.anchoredPosition = new Vector2(BarX - BarWidth * 0.5f + width * 0.5f, DistanceY);
            _value.text = GameSettings.CameraDistanceLabel(settings.CameraDistance);
        }
    }
}
