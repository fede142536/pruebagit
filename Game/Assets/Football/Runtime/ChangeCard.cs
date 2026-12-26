using System.Collections.Generic;
using Football.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>La placa de los cambios, al pie: el escudo y, por renglón, quién sale (en rojo) y quién entra (en verde). Solo presenta.</summary>
    public sealed class ChangeCard
    {
        /// <summary>Cambios que entran en la placa.</summary>
        public const int MaxRows = 5;

        private static readonly Color Dim = new Color(0.04f, 0.06f, 0.09f, 0.92f), Soft = new Color(0.95f, 0.97f, 0.99f), Red = new Color(1f, 0.4f, 0.36f), Green = new Color(0.42f, 0.95f, 0.55f);
        private const float CenterX = 960f, Bottom = 46f, Width = 1240f, TitleHeight = 62f, RowHeight = 62f, Edge = 8f, Pad = 14f, CrestSize = 96f, CrestX = 414f, TitleX = 960f;
        private const float OutX = 755f, InX = 1255f, NameWidth = 440f, NameHeight = 56f, SlideSeconds = 0.3f, SlideDrop = 420f;
        private const int NameFont = 36, TitleFont = 34;

        private readonly GameObject _root;
        private readonly RectTransform _rect;
        private readonly Image _back, _stripe;
        private readonly ClubCrest _crest;
        private readonly Text _title;
        private readonly Text[] _out = new Text[MaxRows], _in = new Text[MaxRows];
        private float _shown;

        /// <summary>Crea la placa (oculta).</summary>
        /// <param name="parent">Área de diseño del lienzo del partido.</param>
        public ChangeCard(Transform parent)
        {
            _root = new GameObject("PlacaDeCambios", typeof(RectTransform));
            _root.transform.SetParent(parent, false);
            _rect = (RectTransform)_root.transform;
            _rect.anchorMin = _rect.anchorMax = _rect.pivot = Vector2.zero;
            _rect.sizeDelta = UiKit.Reference;
            Transform r = _root.transform;
            _back = UiKit.Panel(r, "Fondo", new Vector2(CenterX, 0f), new Vector2(Width, 0f), Dim);
            _stripe = UiKit.Panel(r, "Franja", new Vector2(CenterX, 0f), new Vector2(Width, Edge), Color.white);
            _crest = new ClubCrest(r, new Vector2(CrestX, Bottom + Pad + RowHeight), CrestSize);
            _title = UiKit.Label(r, "Titulo", new Vector2(TitleX, 0f), new Vector2(Width - 240f, TitleHeight), string.Empty, TitleFont, Soft);
            _title.font = UiArt.Title;
            for (int i = 0; i < MaxRows; i++)
            {
                float y = Bottom + Pad + RowHeight * (i + 0.5f);
                _out[i] = UiKit.Label(r, "Sale" + i, new Vector2(OutX, y), new Vector2(NameWidth, NameHeight), string.Empty, NameFont, Red, TextAnchor.MiddleLeft);
                _in[i] = UiKit.Label(r, "Entra" + i, new Vector2(InX, y), new Vector2(NameWidth, NameHeight), string.Empty, NameFont, Green, TextAnchor.MiddleLeft);
            }

            _root.SetActive(false);
        }

        /// <summary>Prepara la placa (sigue oculta).</summary>
        /// <param name="team">Equipo.</param>
        /// <param name="kit">Su camiseta.</param>
        /// <param name="changes">Los cambios.</param>
        public void Set(TeamDefinition team, KitColors kit, IReadOnlyList<ChangePair> changes)
        {
            int rows = Mathf.Min(MaxRows, changes.Count);
            float height = Pad * 2f + TitleHeight + RowHeight * rows, top = Bottom + height;
            Place(_back.rectTransform, Bottom + height * 0.5f, height);
            Place(_stripe.rectTransform, top - Edge * 0.5f, Edge);
            Place(_title.rectTransform, top - Edge - TitleHeight * 0.5f, TitleHeight);
            _stripe.color = kit.Shirt;
            _crest.Set(team);
            _title.text = CareerText.Format(rows > 1 ? "mx.changes_of" : "mx.change_of", team.Name.ToUpperInvariant());
            UiKit.FitToBox(_title);
            for (int i = 0; i < MaxRows; i++)
            {
                bool used = i < rows;
                int k = rows - 1 - i; // el primero, arriba
                _out[i].gameObject.SetActive(used);
                _in[i].gameObject.SetActive(used);
                if (used)
                {
                    _out[i].text = Line("▼", changes[k].OutNumber, changes[k].Out);
                    _in[i].text = Line("▲", changes[k].InNumber, changes[k].In);
                    UiKit.FitToBox(_out[i]);
                    UiKit.FitToBox(_in[i]);
                }
            }

            _shown = 0f;
        }

        private static string Line(string arrow, int number, string name) => arrow + "  " + (number > 0 ? number + "  " : string.Empty) + name.ToUpperInvariant();

        private static void Place(RectTransform rect, float y, float height)
        {
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
        }

        /// <summary>La muestra; entra desde abajo.</summary>
        /// <param name="deltaTime">Segundos.</param>
        public void Update(float deltaTime)
        {
            _root.SetActive(true);
            _shown = Mathf.MoveTowards(_shown, 1f, deltaTime / SlideSeconds);
            float up = 1f - _shown;
            _rect.anchoredPosition = new Vector2(0f, -SlideDrop * up * up);
        }

        /// <summary>La oculta ya.</summary>
        public void Hide() => _root.SetActive(false);
    }
}
