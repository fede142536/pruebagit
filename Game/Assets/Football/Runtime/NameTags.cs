using UnityEngine;
using UnityEngine.UI;
using Football.Core.MatchCore;
using Football.Core.Domain;

namespace Football.Game
{
    /// <summary>Qué nombres se muestran sobre los jugadores.</summary>
    public enum NameMode
    {
        /// <summary>Todos los jugadores.</summary>
        All,
        /// <summary>Solo el jugador controlado y el que lleva el balón.</summary>
        Controlled,
        /// <summary>Ninguno.</summary>
        None
    }

    /// <summary>Nombres sobre la cabeza de los jugadores, en un lienzo propio para no redibujar el resto de la interfaz.</summary>
    public sealed class NameTags
    {
        private const int FontSize = 22;
        private const float FeetOffset = 24f;
        private const int HighlightFontSize = 28;

        private static readonly Color HomeColor = new Color(1f, 1f, 1f, 0.95f);
        private static readonly Color AwayColor = new Color(1f, 0.92f, 0.75f, 0.95f);
        private static readonly Color HighlightColor = new Color(1f, 0.88f, 0.1f);

        private readonly Canvas _canvas;
        private readonly Text[] _labels = new Text[MatchSnapshot.PlayerCount];
        private readonly RectTransform[] _rects = new RectTransform[MatchSnapshot.PlayerCount];
        private readonly Vector2[] _lastPosition = new Vector2[MatchSnapshot.PlayerCount];
        private const float MinMoveSquared = 1f;
        private int _highlighted = -1;
        private int _count;
        private readonly Image[] _booked = new Image[MatchSnapshot.PlayerCount]; // la amarilla, delante del nombre (se crea cuando hace falta)
        private const float BookedGap = 14f;

        /// <summary>Crea las etiquetas (ocultas hasta <see cref="Setup"/>).</summary>
        public NameTags(Transform parent)
        {
            _canvas = UiKit.CreateCanvas("NombresUI", parent, 8);
            for (int i = 0; i < _labels.Length; i++)
            {
                Text label = UiKit.Label(_canvas.transform, "Nombre" + i, Vector2.zero, new Vector2(320f, 40f), string.Empty, FontSize, HomeColor,
                    TextAnchor.MiddleCenter, false); // sin ajuste: se actualiza cada cuadro y cambia de tamaño
                Shadow shadow = label.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
                shadow.effectDistance = new Vector2(2f, -2f);
                _labels[i] = label;
                _rects[i] = (RectTransform)label.transform;
                label.gameObject.SetActive(false);
            }

            _canvas.gameObject.SetActive(false);
        }

        /// <summary>Pone los nombres de los jugadores del partido.</summary>
        public void Setup(MatchEngine engine)
        {
            _count = engine.Players.Length;
            for (int i = _count; i < _labels.Length; i++)
            {
                _labels[i].gameObject.SetActive(false); // partidos con menos jugadores (cancha cerrada)
            }

            for (int i = 0; i < _count; i++)
            {
                MatchPlayer p = engine.Players[i];
                // El dorsal delante del nombre (los jugadores son figuras sin textura: el número va en la etiqueta).
                _labels[i].text = p.Number > 0 ? p.Number + " " + p.Name : p.Name;
                _labels[i].color = p.Team == 0 ? HomeColor : AwayColor;
                _labels[i].fontSize = FontSize;
            }

            _highlighted = -1;
            MarkCards(engine);
            _canvas.gameObject.SetActive(true);
        }

        /// <summary>Marca con una tarjeta a los que tienen amarilla: con otra, se van.</summary>
        /// <param name="engine">El partido.</param>
        public void MarkCards(MatchEngine engine)
        {
            for (int i = 0; i < _count; i++)
            {
                bool booked = engine.Players[i].Yellows > 0;
                if (booked && _booked[i] == null)
                {
                    CardTuning t = ViewTuning.Current.Cards;
                    _booked[i] = UiKit.Panel(_labels[i].transform, "Amonestado", Vector2.zero, new Vector2(t.BadgeWidth, t.BadgeHeight), CardBadges.Yellow);
                    _booked[i].raycastTarget = false;
                }

                if (_booked[i] != null)
                {
                    _booked[i].gameObject.SetActive(booked);
                    PlaceCard(i);
                }
            }
        }

        private void PlaceCard(int i)
        {
            if (_booked[i] != null)
            {
                Vector2 size = _rects[i].sizeDelta;
                _booked[i].rectTransform.anchoredPosition = new Vector2(size.x * 0.5f - _labels[i].preferredWidth * 0.5f - BookedGap, size.y * 0.5f);
            }
        }

        /// <summary>Oculta todas las etiquetas.</summary>
        public void Hide()
        {
            _canvas.gameObject.SetActive(false);
        }

        /// <summary>Vuelve a mostrar las etiquetas (después de la presentación o de una repetición); no hace nada si ya se ven.</summary>
        public void Show()
        {
            if (!_canvas.gameObject.activeSelf)
            {
                _canvas.gameObject.SetActive(true);
            }
        }

        /// <summary>Coloca las etiquetas sobre los jugadores para este fotograma.</summary>
        /// <param name="view">Vista del partido (da la posición en pantalla).</param>
        /// <param name="mode">Qué nombres mostrar.</param>
        /// <param name="controlled">Jugador controlado por la persona, o -1.</param>
        /// <param name="owner">Jugador con el balón, o -1.</param>
        /// <param name="homeTeamColorIndex">Primer índice del equipo visitante (para restaurar colores).</param>
        public void Update(MatchView view, NameMode mode, int controlled, int owner, int homeTeamColorIndex)
        {
            if (controlled != _highlighted)
            {
                if (_highlighted >= 0)
                {
                    _labels[_highlighted].color = _highlighted < homeTeamColorIndex ? HomeColor : AwayColor;
                    _labels[_highlighted].fontSize = FontSize;
                    PlaceCard(_highlighted);
                }

                if (controlled >= 0)
                {
                    _labels[controlled].color = HighlightColor;
                    _labels[controlled].fontSize = HighlightFontSize;
                    PlaceCard(controlled);
                }

                _highlighted = controlled;
            }

            float scale = UiKit.Scale;
            for (int i = 0; i < _count; i++)
            {
                bool wanted = mode == NameMode.All || (mode == NameMode.Controlled && (i == controlled || i == owner));
                Vector3 screen = default;
                bool show = wanted && view.FeetOnScreen(i, out screen);
                GameObject go = _labels[i].gameObject;
                if (go.activeSelf != show)
                {
                    go.SetActive(show);
                }

                if (show)
                {
                    // Debajo de los pies (y del anillo): no tapa al jugador ni choca con la flecha.
                    var target = new Vector2(screen.x / scale, screen.y / scale - FeetOffset);
                    if ((target - _lastPosition[i]).sqrMagnitude >= MinMoveSquared)
                    {
                        _lastPosition[i] = target; // mover un RectTransform marca el lienzo como sucio: solo si se movió al menos un píxel
                        _rects[i].anchoredPosition = target;
                    }
                }
            }
        }
    }
}
