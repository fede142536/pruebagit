using UnityEngine;
using UnityEngine.UI;
using Football.Core.MatchCore;

namespace Football.Game
{
    /// <summary>Tarjetas de cada equipo debajo del marcador: un cartoncito amarillo y uno rojo con la cantidad (si no hay, no se ve nada).</summary>
    public sealed class CardBadges
    {
        /// <summary>Amarillo de las tarjetas.</summary>
        public static readonly Color Yellow = new Color(0.98f, 0.84f, 0.1f);
        /// <summary>Rojo de las tarjetas.</summary>
        public static readonly Color Red = new Color(0.88f, 0.12f, 0.12f);

        private const int Kinds = 2, FontSize = 30;
        private const float LabelWidth = 34f, Back = 0.78f;

        private readonly Image[] _backs = new Image[2], _chips = new Image[2 * Kinds];
        private readonly Text[] _labels = new Text[2 * Kinds];
        private readonly int[] _shown = new int[2 * Kinds];
        private readonly float[] _centers;
        private readonly float _y;

        /// <summary>Crea los cartones, ocultos.</summary>
        /// <param name="parent">El marcador.</param>
        /// <param name="home">Centro del nombre del local.</param>
        /// <param name="away">Centro del nombre del visitante.</param>
        public CardBadges(Transform parent, float home, float away)
        {
            CardTuning t = ViewTuning.Current.Cards;
            _centers = new[] { home, away };
            _y = -(t.BadgeHeight * 0.5f + t.BadgeGap * 2f);
            for (int side = 0; side < 2; side++)
            {
                _backs[side] = UiKit.Panel(parent, "TarjetasFondo" + side, Vector2.zero, Vector2.one, new Color(0.059f, 0.063f, 0.086f, Back));
                _backs[side].raycastTarget = false;
                for (int kind = 0; kind < Kinds; kind++)
                {
                    int k = side * Kinds + kind;
                    _chips[k] = UiKit.Panel(parent, "Tarjeta" + k, Vector2.zero, new Vector2(t.BadgeWidth, t.BadgeHeight), kind == 0 ? Yellow : Red);
                    _chips[k].raycastTarget = false;
                    _labels[k] = UiKit.Label(parent, "TarjetaCantidad" + k, Vector2.zero, new Vector2(LabelWidth, t.BadgeHeight + 8f), string.Empty, FontSize, Color.white, TextAnchor.MiddleLeft);
                }
            }

            Clear();
        }

        /// <summary>Partido nuevo: sin tarjetas.</summary>
        public void Clear()
        {
            for (int k = 0; k < _shown.Length; k++)
            {
                _shown[k] = 0;
            }

            Refresh(0);
            Refresh(1);
        }

        /// <summary>Pone las tarjetas de un equipo; solo se redibuja si cambiaron.</summary>
        /// <param name="side">0 = el de la izquierda del marcador, 1 = el de la derecha.</param>
        /// <param name="yellows">Amarillas.</param>
        /// <param name="reds">Rojas.</param>
        public void Show(int side, int yellows, int reds)
        {
            int k = side * Kinds;
            if (_shown[k] == yellows && _shown[k + 1] == reds)
            {
                return;
            }

            _shown[k] = yellows;
            _shown[k + 1] = reds;
            Refresh(side);
        }

        private void Refresh(int side)
        {
            CardTuning t = ViewTuning.Current.Cards;
            float each = t.BadgeWidth + t.BadgeGap + LabelWidth, width = 0f;
            for (int kind = 0; kind < Kinds; kind++)
            {
                width += _shown[side * Kinds + kind] > 0 ? each : 0f;
            }

            _backs[side].gameObject.SetActive(width > 0f);
            _backs[side].rectTransform.anchoredPosition = new Vector2(_centers[side], _y);
            _backs[side].rectTransform.sizeDelta = new Vector2(width + t.BadgeGap * 2f, t.BadgeHeight + t.BadgeGap * 2f);
            float x = _centers[side] - width * 0.5f + t.BadgeGap;
            for (int kind = 0; kind < Kinds; kind++)
            {
                int k = side * Kinds + kind;
                bool on = _shown[k] > 0;
                _chips[k].gameObject.SetActive(on);
                _labels[k].gameObject.SetActive(on);
                if (on)
                {
                    _chips[k].rectTransform.anchoredPosition = new Vector2(x + t.BadgeWidth * 0.5f, _y);
                    ((RectTransform)_labels[k].transform).anchoredPosition = new Vector2(x + t.BadgeWidth + t.BadgeGap + LabelWidth * 0.5f, _y);
                    _labels[k].text = _shown[k].ToString();
                    x += each;
                }
            }
        }
    }
}
