using System;
using Football.Core.Common;
using Football.Core.Data;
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
        private const int PerPage = 5;
        private static readonly int Cards = Formations.All.Length;
        private readonly GameObject[] _groups = new GameObject[Cards];
        private readonly UiButton _prev, _next;
        private readonly Text _pageNumber;
        private int _page;
        private const float CardWidth = 356f, CardHeight = 850f, CardGap = 14f, CardY = 505f;
        private const float PitchWidth = 300f, PitchHeight = 290f, PitchY = 700f, Dot = 26f;
        private static readonly Color Grass = new Color(0.10f, 0.36f, 0.16f, 1f), Line = new Color(1f, 1f, 1f, 0.4f);

        private readonly GameObject _root;
        private readonly UiButton[] _cards = new UiButton[Cards];
        private readonly Text[] _rating = new Text[Cards];
        private readonly Text _rival, _clubName;
        private readonly ClubCrest _clubCrest;
        private readonly Image[,] _shirts;
        private readonly Image[] _activeStrips;

        /// <summary>Está abierto.</summary>
        public bool Visible => _root.activeSelf;

        /// <summary>Crea el panel (oculto) por encima de la pantalla.</summary>
        /// <param name="parent">Área de diseño de la pantalla.</param>
        public FormationPicker(Transform parent, bool career = false)
        {
            Transform root = CareerPage.CreateGroup(parent, "ElegirFormacion");
            _root = root.gameObject;
            UiKit.Panel(root, "Velo", UiKit.Reference * 0.5f, UiKit.FullScreenSize, new Color(0.02f, 0.03f, 0.06f, 0.985f));
            if (career)
            {
                UiArt.StadiumPanel(root, new Vector2(960f, 1003f), new Vector2(1850f, 125f), new Color(0.26f, 0.33f, 0.42f));
                _clubCrest = new ClubCrest(root, new Vector2(105f, 1003f), 92f);
                _clubName = UiKit.Label(root, "Club", new Vector2(445f, 1030f), new Vector2(555f, 48f), string.Empty, 32, UiTheme.Text, TextAnchor.MiddleLeft);
                _shirts = new Image[Cards, 11];
                _activeStrips = new Image[Cards];
            }
            UiTheme.Heading(root, "Titulo", career ? new Vector2(540f, 974f) : new Vector2(560f, 1010f), new Vector2(career ? 750f : 1000f, 64f), Locale.Get("formation.title"), career ? 35 : 48, UiTheme.Text);
            _rival = UiKit.Label(root, "Rival", new Vector2(1460f, 1010f), new Vector2(800f, 60f), string.Empty, 28, UiTheme.Gold, TextAnchor.MiddleRight);

            for (int i = 0; i < Cards; i++)
            {
                Transform group = CareerPage.CreateGroup(root, "Esquema" + i);
                _groups[i] = group.gameObject;
                int count = Mathf.Min(PerPage, Cards - i / PerPage * PerPage);
                Build(group, i, 960f + (i % PerPage - (count - 1) * 0.5f) * (CardWidth + CardGap));
            }

            _prev = UiKit.Button(root, "Anterior", new Vector2(1440f, 42f), new Vector2(120f, 65f), "<", 30, UiTheme.Button);
            _next = UiKit.Button(root, "Siguiente", new Vector2(1780f, 42f), new Vector2(120f, 65f), ">", 30, UiTheme.Button);
            _pageNumber = UiKit.Label(root, "Pagina", new Vector2(1610f, 42f), new Vector2(180f, 52f), "", 27, UiTheme.Text);
            UiKit.Label(root, "Cerrar", new Vector2(680f, 40f), new Vector2(1230f, 44f), Locale.Get("formation.close"), 26, UiTheme.TextDim);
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
            if (_shirts != null)
            {
                _activeStrips[i] = UiKit.Panel(root, "EsquemaActivo", new Vector2(x, 924f), new Vector2(CardWidth - 12f, 8f), UiTheme.Accent);
                for (int end = -1; end <= 1; end += 2)
                {
                    float goal = PitchY + end * PitchHeight * 0.5f;
                    UiKit.Panel(root, "Area", new Vector2(x, goal - end * 40f), new Vector2(130f, 3f), Line);
                    foreach (int side in new[] { -1, 1 })
                        UiKit.Panel(root, "Area", new Vector2(x + side * 65f, goal - end * 20f), new Vector2(3f, 40f), Line);
                }
            }
            int player = 0;
            foreach (FormationSlot slot in f.Slots)
            {
                var at = new Vector2(x - slot.Y * PitchWidth * 0.42f, PitchY - PitchHeight * 0.45f + slot.X / 0.75f * PitchHeight * 0.86f);
                if (_shirts != null && slot.Role != Position.Goalkeeper)
                    _shirts[i, player] = UiKit.Panel(root, "Camiseta", at, new Vector2(37f, 28f), Color.white);
                else
                    UiKit.Panel(root, "Punto", at, new Vector2(Dot, Dot), slot.Role == Position.Goalkeeper ? UiTheme.Gold : Color.white, true);
                player++;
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
        public void Show(string current, Func<Formation, float> rating, string rival = "", TeamDefinition club = null, int kit = 0)
        {
            if (_shirts != null && club != null)
            {
                _clubName.text = club.Name;
                _clubCrest.Set(club);
                var colors = KitColors.From(kit == 1 ? club.Away : club.Home);
                Sprite shirt = KitSprite.Shirt(colors, LineupBoard.ReadableOn(colors.Shirt));
                foreach (Image token in _shirts) if (token != null) token.sprite = shirt;
            }
            for (int i = 0; i < Cards; i++)
            {
                Formation f = Formations.All[i];
                _cards[i].Background.color = f.Name == current ? UiTheme.Selected : UiTheme.Card;
                if (_activeStrips != null) _activeStrips[i].gameObject.SetActive(f.Name == current);
                float r = rating == null ? 0f : rating(f);
                _rating[i].text = r > 0f ? string.Format(Locale.Get("formation.rating"), r.ToString("0.0", NumberText.Format)) : string.Empty;
            }

            SetPage(Mathf.Max(0, Array.FindIndex(Formations.All, f => f.Name == current)) / PerPage);
            _rival.text = rival;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
        }

        /// <summary>Procesa un toque: cierra el panel y devuelve la formación tocada, o null si se tocó afuera.</summary>
        /// <param name="point">Punto en el área de diseño.</param>
        public Formation Tap(Vector2 point)
        {
            if (_prev.Root.activeSelf && _prev.Contains(point)) { SetPage(_page - 1); return null; }
            if (_next.Root.activeSelf && _next.Contains(point)) { SetPage(_page + 1); return null; }
            Hide();
            for (int i = 0; i < Cards; i++)
            {
                if (i / PerPage == _page && _cards[i].Contains(point))
                {
                    return Formations.All[i];
                }
            }

            return null;
        }

        private void SetPage(int page)
        {
            int pages = (Cards + PerPage - 1) / PerPage;
            _page = Mathf.Clamp(page, 0, pages - 1);
            for (int i = 0; i < Cards; i++) _groups[i].SetActive(i / PerPage == _page);
            _prev.SetVisible(_page > 0);
            _next.SetVisible(_page + 1 < pages);
            _pageNumber.text = (_page + 1) + " / " + pages;
        }

        /// <summary>Cierra el panel.</summary>
        public void Hide() => _root.SetActive(false);
    }
}
