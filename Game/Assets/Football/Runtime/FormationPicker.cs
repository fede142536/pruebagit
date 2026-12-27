using System;
using Football.Core.Common;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Las cinco formaciones una al lado de la otra: el dibujo en una cancha chica, a qué juega, en qué es fuerte y qué deja (D-295). Se abre
    /// tocando el nombre de la formación en la alineación (amistoso y carrera) y en «Plantel y táctica» durante el partido; tocar una la elige.
    /// </summary>
    public sealed class FormationPicker
    {
        private const int Cards = 5;
        private const float CardWidth = 356f, CardHeight = 850f, CardGap = 14f, CardY = 505f;
        private const float PitchWidth = 300f, PitchHeight = 290f, PitchY = 700f, Dot = 26f;
        private static readonly Color Grass = new Color(0.10f, 0.36f, 0.16f, 1f), Line = new Color(1f, 1f, 1f, 0.4f);

        private readonly GameObject _root;
        private readonly UiButton[] _cards = new UiButton[Cards];
        private readonly Text[] _rating = new Text[Cards];
        private readonly Text _rival;

        /// <summary>Está abierto.</summary>
        public bool Visible => _root.activeSelf;

        /// <summary>Crea el panel (oculto) por encima de la pantalla.</summary>
        /// <param name="parent">Área de diseño de la pantalla.</param>
        public FormationPicker(Transform parent)
        {
            Transform root = CareerPage.CreateGroup(parent, "ElegirFormacion");
            _root = root.gameObject;
            UiKit.Panel(root, "Velo", UiKit.Reference * 0.5f, UiKit.FullScreenSize, new Color(0.02f, 0.03f, 0.06f, 0.985f));
            UiTheme.Heading(root, "Titulo", new Vector2(560f, 1010f), new Vector2(1000f, 70f), Locale.Get("formation.title"), 48, UiTheme.Text);
            _rival = UiKit.Label(root, "Rival", new Vector2(1460f, 1010f), new Vector2(800f, 60f), string.Empty, 28, UiTheme.Gold, TextAnchor.MiddleRight);
            float left = 960f - (Cards - 1) * 0.5f * (CardWidth + CardGap);
            for (int i = 0; i < Cards; i++)
            {
                Build(root, i, left + i * (CardWidth + CardGap));
            }

            UiKit.Label(root, "Cerrar", new Vector2(960f, 40f), new Vector2(1400f, 44f), Locale.Get("formation.close"), 26, UiTheme.TextDim);
            _root.SetActive(false);
        }

        /// <summary>Clave de texto de una formación («4-3-1-2» → «formation.4312»).</summary>
        /// <param name="name">Nombre de la formación.</param>
        public static string KeyOf(string name) => "formation." + name.Replace("-", string.Empty);

        private void Build(Transform root, int i, float x)
        {
            Formation f = Formations.All[i];
            string key = KeyOf(f.Name);
            _cards[i] = UiKit.Button(root, "Formacion" + i, new Vector2(x, CardY), new Vector2(CardWidth, CardHeight), string.Empty, 20, UiTheme.Card);
            UiKit.Label(root, "Nombre" + i, new Vector2(x, 890f), new Vector2(CardWidth - 20f, 64f), f.Name, 50, UiTheme.Text);
            UiKit.Panel(root, "Cancha" + i, new Vector2(x, PitchY), new Vector2(PitchWidth, PitchHeight), Grass);
            UiKit.Panel(root, "Mitad" + i, new Vector2(x, PitchY), new Vector2(PitchWidth, 3f), Line);
            foreach (FormationSlot slot in f.Slots)
            {
                var at = new Vector2(x - slot.Y * PitchWidth * 0.42f, PitchY - PitchHeight * 0.45f + slot.X / 0.75f * PitchHeight * 0.86f);
                UiKit.Panel(root, "Punto", at, new Vector2(Dot, Dot), slot.Role == Position.Goalkeeper ? UiTheme.Gold : Color.white, true);
            }

            _rating[i] = UiKit.Label(root, "Media" + i, new Vector2(x, 530f), new Vector2(CardWidth - 20f, 40f), string.Empty, 28, UiTheme.AccentText);
            Block(root, "Idea" + i, x, 442f, 130f, Locale.Get(key + ".idea"), UiTheme.Text);
            Block(root, "Fuerte" + i, x, 300f, 140f, "+ " + Locale.Get(key + ".strong"), UiTheme.PriorityLow);
            Block(root, "Flojo" + i, x, 155f, 140f, "– " + Locale.Get(key + ".weak"), UiTheme.Warning);
        }

        private static void Block(Transform root, string name, float x, float y, float height, string text, Color color)
        {
            UiKit.Label(root, name, new Vector2(x, y), new Vector2(CardWidth - 36f, height), text, 25, color, TextAnchor.UpperLeft);
        }

        /// <summary>Abre el panel.</summary>
        /// <param name="current">Formación en uso.</param>
        /// <param name="rating">Media del once con cada formación (0 = no se muestra), o null.</param>
        /// <param name="rival">Aviso sobre el rival, arriba a la derecha (puede ser vacío).</param>
        public void Show(string current, Func<Formation, float> rating, string rival = "")
        {
            for (int i = 0; i < Cards; i++)
            {
                Formation f = Formations.All[i];
                _cards[i].Background.color = f.Name == current ? UiTheme.Selected : UiTheme.Card;
                float r = rating == null ? 0f : rating(f);
                _rating[i].text = r > 0f ? string.Format(Locale.Get("formation.rating"), r.ToString("0.0", NumberText.Format)) : string.Empty;
            }

            _rival.text = rival;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
        }

        /// <summary>Procesa un toque: cierra el panel y devuelve la formación tocada, o null si se tocó afuera.</summary>
        /// <param name="point">Punto en el área de diseño.</param>
        public Formation Tap(Vector2 point)
        {
            Hide();
            for (int i = 0; i < Cards; i++)
            {
                if (_cards[i].Contains(point))
                {
                    return Formations.All[i];
                }
            }

            return null;
        }

        /// <summary>Cierra el panel.</summary>
        public void Hide() => _root.SetActive(false);
    }
}
