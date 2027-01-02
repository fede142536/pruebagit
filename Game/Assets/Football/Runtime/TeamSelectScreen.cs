using System;
using UnityEngine;
using UnityEngine.UI;
using Football.Core.Common;
using Football.Core.Data;
using Football.Core.MatchCore;

namespace Football.Game
{
    /// <summary>Acción pedida en la pantalla de equipos.</summary>
    public enum TeamSelectAction
    {
        /// <summary>Ninguna.</summary>
        None,
        /// <summary>Volver al menú principal.</summary>
        Back,
        /// <summary>Pasar a los ajustes del partido.</summary>
        Continue,
        /// <summary>Editar la alineación de tu equipo.</summary>
        EditHomeLineup,
        /// <summary>Editar la alineación del rival.</summary>
        EditAwayLineup,
        /// <summary>Editar la camiseta CASA del equipo elegido.</summary>
        EditKit
    }

    /// <summary>
    /// Elección de clubes con las dos equipaciones en cancha y una grilla paginada para el lado activo.
    /// </summary>
    public sealed class TeamSelectScreen : MenuScreenBase
    {
        private const int Columns = 6, PageSize = Columns * 3;
        private static readonly Vector2 CardSize = new Vector2(287f, 92f);
        private const int MaxRandomTries = 100;
        private static readonly string[] FilterTiers = { null, "Big", "Mid", "Development" };
        private readonly string[] _filterLabels = Locale.Many("team.filter", 4);
        private static readonly Color CardColor = UiTheme.Button;

        private sealed class ClubCard
        {
            /// <summary>Club que muestra (índice en <see cref="TeamCatalog.FriendlyTeams"/>), o −1.</summary>
            public int Team = -1;
            public UiButton Button;
            public Image Frame;
            public ClubCrest Crest;
            public Text Name, Rating;

            /// <summary>Muestra un club, o esconde la tarjeta.</summary>
            /// <param name="team">Índice en <see cref="TeamCatalog.FriendlyTeams"/>; −1 = ninguno.</param>
            public void Show(int team)
            {
                bool visible = team >= 0;
                if (visible && team != Team)
                {
                    TeamDefinition club = TeamCatalog.FriendlyTeams[team];
                    Crest.Set(club);
                    Name.text = TeamCatalog.ScoreboardName(club);
                    Rating.text = Mathf.RoundToInt(TeamCatalog.FriendlyRating(team)).ToString();
                }

                Team = team;
                Button.SetVisible(visible);
                Crest.SetVisible(visible);
                Name.gameObject.SetActive(visible);
                Rating.gameObject.SetActive(visible);
                if (!visible)
                {
                    Frame.gameObject.SetActive(false);
                }
            }
        }

        private readonly FriendlySetup _setup;
        private readonly ClubCard[] _cards = new ClubCard[PageSize];
        private readonly UiButton[] _sideTabs = new UiButton[2];
        private readonly UiButton _random, _back, _continue, _lineup;
        private readonly UiButton[] _kitButtons = new UiButton[2];
        private readonly ClubCrest[] _crests = new ClubCrest[2];
        private readonly Text[] _names = new Text[2], _info = new Text[2], _players = new Text[2];
        private readonly StarRating[] _stars = new StarRating[2];
        private readonly KitShowroom[] _showrooms = new KitShowroom[2];
        private readonly Text _clash;
        private readonly UiButton _editKit;
        private readonly IRandom _randomSource = new SeededRandom((ulong)DateTime.Now.Ticks);
        private readonly UiButton _prevPage, _nextPage, _filter, _league;
        private readonly PickerDialog _picker;
        private readonly Text _pageLabel;
        private readonly System.Collections.Generic.List<int> _shown = new System.Collections.Generic.List<int>();
        private int _side, _page, _filterIndex;
        private string _leagueKey; // null = todas

        /// <summary>Lado elegido en las pestañas: 0 = tu equipo, 1 = el rival.</summary>
        public int Side => _side;

        /// <summary>Acción pedida en este fotograma.</summary>
        public TeamSelectAction Action { get; private set; }

        /// <summary>Crea la pantalla.</summary>
        public TeamSelectScreen(Transform parent, PointerInput pointers, FriendlySetup setup) : base(parent, pointers, "EquiposUI")
        {
            _setup = setup;
            Title(Locale.Get("team.title"));
            _random = UiKit.Button(Root, "Aleatorio", new Vector2(1465f, 1003f), new Vector2(270f, 70f), Locale.Get("team.random"), 30, UiTheme.AccentDark);
            _back = UiKit.Button(Root, "Atras", new Vector2(1745f, 1003f), new Vector2(240f, 70f), Locale.Get("common.back"), 30, UiTheme.Button);
            var backdrop = UiKit.Panel(Root, "Cancha", new Vector2(960f, 762f), new Vector2(1810f, 384f), new Color(0.72f, 0.78f, 0.84f));
            Texture2D ground = Resources.Load<Texture2D>("MiniStadium/friendly_ground");
            if (ground != null)
                backdrop.sprite = Sprite.Create(ground, new Rect(0f, 0f, ground.width, ground.height), new Vector2(0.5f, 0.5f));
            for (int side = 0; side < 2; side++)
            {
                bool home = side == 0;
                float x = home ? 349f : 1571f;
                UiKit.Panel(Root, "Ficha" + side, new Vector2(x, 762f), new Vector2(586f, 384f), new Color(0.035f, 0.06f, 0.10f, 0.88f));
                _sideTabs[side] = UiKit.Button(Root, "Lado" + side, new Vector2(x, 908f), new Vector2(490f, 64f),
                    Locale.Get(home ? "team.yours" : "team.rival"), 27, UiTheme.Button);
                _crests[side] = new ClubCrest(Root, new Vector2(x - 199f, 775f), 110f);
                _names[side] = UiKit.Label(Root, "Nombre" + side, new Vector2(x + 60f, 800f), new Vector2(388f, 76f), string.Empty, 48, UiTheme.Text, TextAnchor.MiddleLeft);
                _stars[side] = new StarRating(Root, new Vector2(x - 65f, 737f));
                _info[side] = UiKit.Label(Root, "Datos" + side, new Vector2(x, 676f), new Vector2(510f, 47f), string.Empty, 25, UiTheme.Text);
                _players[side] = UiKit.Label(Root, "Titulares" + side, new Vector2(x, 612f), new Vector2(520f, 60f), string.Empty, 25, UiTheme.TextDim);
                _showrooms[side] = new KitShowroom(Root, new Vector2(home ? 770f : 1150f, 762f), new Vector2(252f, 384f), side, -90f);
                _showrooms[side].SetFixedHeading(true, home ? -72f : -108f);
                _sideTabs[side].Center = new Vector2(x, 762f);
                _sideTabs[side].Size = new Vector2(586f, 384f);
            }
            UiKit.Label(Root, "Cruce", new Vector2(960f, 762f), new Vector2(105f, 65f), "VS", 44, UiTheme.Text);
            _league = UiKit.Button(Root, "Liga", new Vector2(340f, 514f), new Vector2(564f, 72f), string.Empty, 31, UiTheme.AccentDark);
            _filter = UiKit.Button(Root, "Filtro", new Vector2(795f, 514f), new Vector2(314f, 72f), _filterLabels[0], 26, UiTheme.Button);
            _prevPage = UiKit.Button(Root, "Anterior", new Vector2(1500f, 514f), new Vector2(90f, 72f), "<", 35, UiTheme.Button);
            _pageLabel = UiKit.Label(Root, "Pagina", new Vector2(1650f, 514f), new Vector2(204f, 46f), string.Empty, 25, UiTheme.TextDim);
            _nextPage = UiKit.Button(Root, "Siguiente", new Vector2(1820f, 514f), new Vector2(90f, 72f), ">", 35, UiTheme.Button);
            for (int i = 0; i < PageSize; i++) _cards[i] = BuildClubCard(i);

            string[] kitNames = { Locale.Get("team.kit_home"), Locale.Get("team.kit_away") };
            for (int k = 0; k < 2; k++)
                _kitButtons[k] = UiKit.Button(Root, "Camiseta" + k, new Vector2(184f + k * 265f, 88f), new Vector2(252f, 82f), kitNames[k], 26, UiTheme.Button);
            _editKit = UiKit.Button(Root, "EditarCamiseta", new Vector2(756f, 88f), new Vector2(325f, 82f), Locale.Get("kit.edit"), 27, UiTheme.Button);
            _lineup = UiKit.Button(Root, "Alineacion", new Vector2(1138f, 88f), new Vector2(405f, 82f), Locale.Get("team.edit_lineup"), 27, UiTheme.Button);
            _continue = UiKit.Button(Root, "Continuar", new Vector2(1658f, 88f), new Vector2(410f, 82f), Locale.Get("team.continue"), 35, UiTheme.AccentDark);
            _clash = UiKit.Label(Root, "Choque", new Vector2(960f, 23f), new Vector2(1740f, 36f), string.Empty, 23, UiTheme.Warning);
            _picker = new PickerDialog(Root);
        }

        private static Vector2 SlotCenter(int slot) =>
            new Vector2(207.5f + (slot % Columns) * 301f, 414f - (slot / Columns) * 102f);

        private ClubCard BuildClubCard(int index)
        {
            Vector2 center = SlotCenter(index);
            var card = new ClubCard();
            card.Frame = UiKit.Panel(Root, "Marco" + index, center, CardSize + new Vector2(6f, 6f), UiTheme.Accent);
            card.Button = UiKit.Button(Root, "Club" + index, center, CardSize, string.Empty, 10, CardColor);
            card.Crest = new ClubCrest(Root, center + new Vector2(-104f, 0f), 66f);
            card.Name = UiKit.Label(Root, "NombreClub" + index, center + new Vector2(24f, 0f), new Vector2(178f, 76f),
                string.Empty, 27, UiTheme.Text, TextAnchor.MiddleLeft);
            card.Name.font = UiArt.Button;
            card.Rating = UiKit.Label(Root, "Media" + index, center + new Vector2(124f, 0f), new Vector2(36f, 36f), string.Empty, 19, UiTheme.Gold);
            return card;
        }

        /// <inheritdoc />
        public override void Show()
        {
            Action = TeamSelectAction.None;
            base.Show();
            _leagueKey = TeamCatalog.LeagueOf(TeamCatalog.FriendlyTeams[_setup.Team(_side)]); // se abre en la liga del club elegido
            FollowChosen();
            Refresh();
            foreach (var figure in _showrooms) figure.SetVisible(true);
        }

        /// <inheritdoc />
        public override void Hide()
        {
            base.Hide();
            foreach (var figure in _showrooms) figure?.SetVisible(false); // sin pantalla a la vista, la cámara de la vitrina no dibuja
        }

        /// <summary>Muestra la liga y la página donde está el club elegido.</summary>
        private void FollowChosen()
        {
            int chosen = _setup.Team(_side);
            if (_leagueKey != null || !_shown.Contains(chosen))
            {
                _leagueKey = TeamCatalog.LeagueOf(TeamCatalog.FriendlyTeams[chosen]);
            }

            RebuildShown();
            if (!_shown.Contains(chosen))
            {
                _filterIndex = 0; // el club elegido quedó fuera del filtro: se vuelve a ver todos
                RebuildShown();
            }

            _page = Mathf.Max(0, _shown.IndexOf(chosen)) / PageSize;
        }

        private void RebuildShown()
        {
            _shown.Clear();
            for (int i = 0; i < TeamCatalog.FriendlyTeams.Length; i++)
            {
                TeamDefinition team = TeamCatalog.FriendlyTeams[i];
                if ((_leagueKey == null || TeamCatalog.LeagueOf(team) == _leagueKey) && (FilterTiers[_filterIndex] == null || team.Club?.Tier == FilterTiers[_filterIndex]))
                {
                    _shown.Add(i);
                }
            }
        }

        private void Refresh()
        {
            int chosen = _setup.Team(_side), other = _setup.Team(1 - _side);
            RebuildShown();
            int pages = Mathf.Max(1, (_shown.Count + PageSize - 1) / PageSize);
            _page = Mathf.Clamp(_page, 0, pages - 1);
            _pageLabel.text = (_page + 1) + " / " + pages + "  ·  " + _shown.Count;
            _league.Label.text = TeamCatalog.LeagueLabel(_leagueKey);
            _filter.Label.text = _filterLabels[_filterIndex];
            _prevPage.SetVisible(pages > 1);
            _nextPage.SetVisible(pages > 1);
            for (int i = 0; i < PageSize; i++)
            {
                int position = _page * PageSize + i;
                ClubCard card = _cards[i];
                card.Show(position < _shown.Count ? _shown[position] : -1);
                if (card.Team >= 0)
                {
                    card.Frame.gameObject.SetActive(card.Team == chosen);
                    card.Button.Background.color = card.Team == chosen ? UiTheme.Selected : card.Team == other ? new Color(0.08f, 0.09f, 0.12f, 0.92f) : CardColor;
                    card.Name.color = card.Team == other ? UiTheme.TextMuted : UiTheme.Text;
                }
            }

            for (int s = 0; s < 2; s++)
            {
                _sideTabs[s].Background.color = s == _side ? UiTheme.Selected : UiTheme.Button;

                TeamDefinition team = _setup.Definition(s);
                SquadSelection squad = _setup.Squad(s);
                float rating = TeamCatalog.FriendlyRating(_setup.Team(s));
                _crests[s].Set(team);
                _names[s].text = team.Name;
                _stars[s].Set(rating);
                _info[s].text = Locale.Get("team.avg") + " " + rating.ToString("F0") + "  ·  " + squad.Formation.Name + "  ·  " + TeamCatalog.StyleLabel(team.Style);
                var leaders = new System.Collections.Generic.List<int>(squad.Starters);
                leaders.Sort((a, b) => team.Players[b].Rating.CompareTo(team.Players[a].Rating));
                _players[s].text = string.Join("  ·  ", leaders.GetRange(0, Mathf.Min(3, leaders.Count)).ConvertAll(i => team.Players[i].Name));
                _showrooms[s].SetKit(ChestCrests.Wear(_setup.KitOf(s), team));
            }
            for (int k = 0; k < 2; k++)
                _kitButtons[k].Background.color = k == _setup.Kit(_side) ? UiTheme.AccentDark : UiTheme.Button;
            KitPairing worn = _setup.MatchKits;
            bool mine = worn.First != _setup.Kit(0), theirs = worn.Second != _setup.Kit(1);
            _clash.text = mine && theirs ? Locale.Get("team.kitclash.both") : mine ? Locale.Get("team.kitclash.own") : theirs ? Locale.Get("team.kitclash") : string.Empty;
        }

        private void PickLeague()
        {
            var keys = new System.Collections.Generic.List<string> { null };
            keys.AddRange(TeamCatalog.FriendlyLeagues);
            _picker.Show(Locale.Get("team.league.pick"), keys.ConvertAll(TeamCatalog.LeagueLabel).ToArray(), keys.IndexOf(_leagueKey), i =>
            {
                _leagueKey = keys[i];
                _filterIndex = _page = 0;
            });
        }

        /// <summary>Procesa los toques del fotograma.</summary>
        public void Update()
        {
            Action = TeamSelectAction.None;
            foreach (var figure in _showrooms) figure.Update(Time.unscaledDeltaTime);
            if (BackKey)
            {
                if (_picker.Visible)
                {
                    _picker.Hide();
                    return;
                }

                Action = TeamSelectAction.Back;
                return;
            }

            int n = Taps(out Vector2[] taps);
            for (int t = 0; t < n; t++)
            {
                Vector2 p = taps[t];
                if (_picker.Visible)
                {
                    _picker.Tap(p);
                    Refresh();
                    continue;
                }

                for (int s = 0; s < 2; s++)
                {
                    if (_sideTabs[s].Contains(p) && _side != s)
                    {
                        _side = s;
                        FollowChosen(); // a la vista, el club que ese lado ya tiene
                    }

                    if (_kitButtons[s].Contains(p))
                    {
                        _setup.SetKit(_side, s);
                    }
                }

                foreach (ClubCard card in _cards)
                {
                    if (card.Team >= 0 && card.Button.Contains(p))
                    {
                        _setup.SetTeam(_side, card.Team);
                    }
                }

                if (_league.Contains(p))
                {
                    PickLeague();
                }
                else if (_filter.Contains(p))
                {
                    _filterIndex = (_filterIndex + 1) % FilterTiers.Length;
                    _page = 0;
                }
                else if (_prevPage.Root.activeSelf && _prevPage.Contains(p))
                {
                    _page--;
                }
                else if (_nextPage.Root.activeSelf && _nextPage.Contains(p))
                {
                    _page++;
                }
                else if (_random.Contains(p))
                {
                    for (int tries = 0; tries < MaxRandomTries && _shown.Count > 0 && !_setup.SetTeam(_side, _shown[_randomSource.NextInt(0, _shown.Count)]); tries++)
                    {
                    }

                    FollowChosen();
                }
                else if (_lineup.Contains(p))
                {
                    Action = _side == 0 ? TeamSelectAction.EditHomeLineup : TeamSelectAction.EditAwayLineup;
                }
                else if (_editKit.Contains(p))
                {
                    Action = TeamSelectAction.EditKit;
                }
                else if (_back.Contains(p))
                {
                    Action = TeamSelectAction.Back;
                }
                else if (_continue.Contains(p))
                {
                    Action = TeamSelectAction.Continue;
                }

                Refresh();
            }
        }
    }
}
